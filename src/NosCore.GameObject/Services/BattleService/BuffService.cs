//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Messaging.Events;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

// Buffs live on a per-entity ConcurrentDictionary keyed by CardId. Re-applying refreshes
// ExpiresAt rather than stacking — matches the one-icon-per-card client convention.
// Expiration is pull-based: the map's life loop asks BuffSystem which entities are due and
// calls TickAsync on those, so the service needs no timers or background tasks.
public sealed class BuffService(IClock clock, ICardCatalog cardCatalog,
    IRandomProvider randomProvider, IDebuffResistanceService debuffResistanceService, IGameEventDispatcher gameEvents,
    ITargetResolver targetResolver) : IBuffService
{
    private const int AllianceRange = 5;
    private const int NearbyAllyRange = 2;

    private static readonly IReadOnlyCollection<BuffInstance> EmptyBuffs = Array.Empty<BuffInstance>();
    private static readonly IReadOnlyList<BuffInstance> EmptyExpired = Array.Empty<BuffInstance>();
    private const byte CardArgument = 3;

    public async Task ApplyAsync(IAliveEntity target, CardDto card, IReadOnlyList<BCardDto> bCards, IAliveEntity? caster, int overrideDuration = -1)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        bCards = RollChances(bCards);
        var now = clock.GetCurrentInstant();
        var durationMs = overrideDuration >= 0 ? overrideDuration : card.Duration * 100;
        var sideEffects = card.Delay > 0 ? bCards.Where(b => b.IsSideEffect).ToArray() : [];
        // A card with no duration in the data lasts until something removes it.
        var buff = new BuffInstance(
            CardId: card.CardId,
            BuffType: ClassifyBuffType(card),
            Caster: caster,
            StartedAt: now,
            ExpiresAt: durationMs == 0 && overrideDuration < 0 ? Instant.MaxValue : now.Plus(Duration.FromMilliseconds(durationMs)),
            BCards: sideEffects.Length == 0 ? bCards : bCards.Except(sideEffects).ToArray())
        {
            Level = card.Level,
            CasterLevel = caster?.Level,
            HasLastingEffect = card.HasLastingEffect,
            PendingSideEffects = sideEffects,
            SideEffectsAt = now.Plus(Duration.FromMilliseconds(card.Delay * 100)),
        };

        await CleanseAsync(target, bCards);
        await ReplaceSameGroupAsync(target, buffs, card);
        var alreadyRunning = buffs.TryGetValue(card.CardId, out var running) && running.ExpiresAt > now;
        buffs.AddOrUpdate(card.CardId, buff, (_, current) => Refresh(current, buff, now));
        // A new roll can drop an attack or movement block the running application had.
        await NotifyMovementAsync(target, running is { } previous
            ? buff with { BCards = [.. buff.BCards, .. previous.BCards] }
            : buff);

        // Notify the client so the buff icon appears + the visual effect plays. The
        // client expects duration in deciseconds (same unit as the `bf` packet docs);
        // BuffLevel is the caster's level so the icon shows the effect tier.
        if (target.MapInstance != null)
        {
            var level = caster?.Level ?? 0;
            await target.MapInstance.SendPacketAsync(new BfPacket
            {
                VisualType = target.VisualType,
                VisualId = target.VisualId,
                Buff = new BfPacket.BuffElementSubPacket
                {
                    ChargeValue = 0,
                    BuffId = card.CardId,
                    Duration = durationMs / 100,
                },
                BuffLevel = level,
            });

            // Ending the effect first starts it over on a card applied again.
            if (card.HasLastingEffect)
            {
                await target.MapInstance.SendPacketAsync(target.GenerateBfe(card.CardId, Duration.Zero));
                await target.MapInstance.SendPacketAsync(target.GenerateBfe(card.CardId, Duration.FromMilliseconds(durationMs)));
            }

            if (target.GenerateShadow(buff, true) is { } shadow)
            {
                await target.MapInstance.SendPacketAsync(shadow);
            }
        }

        if (!alreadyRunning)
        {
            await AnnounceAsync(target, buff, Game18NConstString.UnderEffect);
        }

        await ApplyOnceAsync(target, buff);
    }

    // Lines without an interval act once, when the card lands: the HP and MP changes of types 22, 23
    // and 37, and the 37/51 spread.
    private async Task ApplyOnceAsync(IAliveEntity target, BuffInstance buff)
    {
        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0 && IsSpread(b.Effect())))
        {
            await SpreadAsync(target, bCard, 1);
        }

        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0 && IsCardChance(b.Effect())))
        {
            await CauseOrRemoveCardAsync(target, buff, bCard, 1);
        }

        // Type 87 subtype 4: a bad card that may strip one of its bearer's good cards as it lands.
        foreach (var bCard in buff.BCards.Where(b => b.Effect() == BCardEffect.RemoveEnemyBuffChance && randomProvider.RollsPercent(b.FirstData)))
        {
            var good = GetActiveBuffs(target).Where(b => b.BuffType == BuffType.Good && !b.Static).ToList();
            if (good.Count > 0)
            {
                await RemoveAsync(target, good[randomProvider.Next(0, good.Count)].CardId);
            }
        }

        long hpGain = 0, hpLoss = 0, mpGain = 0, mpLoss = 0, drained = 0, casterShare = 0;
        foreach (var bCard in buff.BCards.Where(b => b.ThirdData <= 0))
        {
            var amount = BattleStatsProvider.ScaleByLevel(bCard, target.Level);
            var fixedAmount = BattleStatsProvider.ScaleByLevel(bCard, buff.CasterLevel ?? target.Level);
            switch (bCard.Effect())
            {
                case BCardEffect.HpmpHpRestored or BCardEffect.HealingBurningAndCastingRestoreHp: hpGain += fixedAmount; break;
                case BCardEffect.HpmpHpReduced or BCardEffect.HealingBurningAndCastingDecreaseHp: hpLoss += fixedAmount; break;
                case BCardEffect.HpmpMpRestored or BCardEffect.HealingBurningAndCastingRestoreMp: mpGain += fixedAmount; break;
                case BCardEffect.HpmpMpReduced or BCardEffect.HealingBurningAndCastingDecreaseMp: mpLoss += fixedAmount; break;
                case BCardEffect.RecoveryAndDamagePercentHpRecovered: hpGain += (long)target.MaxHp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentHpReduced: hpLoss += (long)target.MaxHp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentMpRecovered: mpGain += (long)target.MaxMp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentMpReduced: mpLoss += (long)target.MaxMp * amount / 100; break;
                case BCardEffect.HpmpRestoreDecreasedHp: hpGain += (long)(target.MaxHp - target.Hp) * amount / 100; break;
                case BCardEffect.HpmpDecreaseRemainingHp: hpLoss += (long)target.Hp * amount / 100; break;
                case BCardEffect.HpmpRestoreDecreasedMp: mpGain += (long)(target.MaxMp - target.Mp) * amount / 100; break;
                case BCardEffect.HpmpDecreaseRemainingMp: mpLoss += (long)target.Mp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentEnemyHpDrained:
                    drained += fixedAmount;
                    casterShare = Math.Max(casterShare, bCard.SecondData);
                    break;
            }
        }

        hpLoss += drained;
        if ((hpGain == 0 && hpLoss == 0 && mpGain == 0 && mpLoss == 0) || !target.IsAlive)
        {
            return;
        }

        hpGain = BlocksHpRecovery(target) ? 0 : hpGain;
        hpLoss = HasEffect(target, BCardEffect.TimeCircleSkillsDisableHpConsumption) ? 0 : hpLoss;
        mpGain = BlocksMpRecovery(target) ? 0 : mpGain;
        mpLoss = HasEffect(target, BCardEffect.TimeCircleSkillsDisableMpConsumption) ? 0 : mpLoss;
        var newHp = (int)Math.Clamp(target.Hp + hpGain - hpLoss, Math.Min(1, target.Hp), target.MaxHp);
        var newMp = (int)Math.Clamp(target.Mp + mpGain - mpLoss, 0, target.MaxMp);
        var hpChange = newHp - target.Hp;
        if (hpChange == 0 && newMp == target.Mp)
        {
            return;
        }

        var mpRanOut = target.Mp > 0 && newMp == 0;
        target.Hp = newHp;
        target.Mp = newMp;
        await ShowVitalsAsync(target, hpChange);
        if (mpRanOut)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }

        var taken = Math.Min(drained, -hpChange);
        if (taken > 0 && buff.Caster is { } caster && target.MapInstance is { } map && IsOn(caster, map))
        {
            await GiveAsync(caster, (int)(taken * casterShare / 100), 0);
        }
    }

    // A card applied again while it still runs keeps pulsing on the rhythm it started with.
    private static BuffInstance Refresh(BuffInstance current, BuffInstance applied, Instant now) =>
        current.ExpiresAt > now && !current.Static
            ? applied with { StartedAt = current.StartedAt, PulsedUntil = current.PulsedUntil, AuraPulsedUntil = current.AuraPulsedUntil }
            : applied;

    public async Task ApplyPermanentAsync(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        var buff = new BuffInstance(
            CardId: card.CardId,
            BuffType: ClassifyBuffType(card),
            Caster: null,
            StartedAt: clock.GetCurrentInstant(),
            ExpiresAt: Instant.MaxValue,
            BCards: bCards,
            Static: true)
        {
            Level = card.Level,
        };

        await CleanseAsync(target, bCards);
        await ReplaceSameGroupAsync(target, buffs, card);
        buffs.AddOrUpdate(card.CardId, buff, (_, _) => buff);
        await NotifyMovementAsync(target, buff);
        await target.SendPacketAsync(new VbPacket { CardId = card.CardId, IsActivated = true });
    }

    public async Task ApplyStaticAsync(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards, Duration duration, short? itemVNum = null)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        await ReplaceSameGroupAsync(target, buffs, card);
        RestoreStatic(target, card, bCards, duration, itemVNum);
        if (buffs.TryGetValue(card.CardId, out var applied))
        {
            await NotifyMovementAsync(target, applied);
        }

        await target.SendPacketAsync(new VbPacket
        {
            CardId = card.CardId,
            IsActivated = true,
            RemainingTime = (int)(duration.TotalMilliseconds / 100)
        });
    }

    public void RestoreStatic(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards, Duration duration, short? itemVNum = null)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        var buff = new BuffInstance(
            CardId: card.CardId,
            BuffType: ClassifyBuffType(card),
            Caster: null,
            StartedAt: now,
            ExpiresAt: now.Plus(duration),
            BCards: bCards,
            Static: true)
        {
            Level = card.Level,
            ItemVNum = itemVNum
        };

        buffs.AddOrUpdate(card.CardId, buff, (_, _) => buff);
    }

    public async Task ShowStaticAsync(PlayerComponentBundle target)
    {
        var now = clock.GetCurrentInstant();
        foreach (var buff in GetActiveBuffs(target).Where(s => s.Static && s.ExpiresAt != Instant.MaxValue))
        {
            await target.SendPacketAsync(new VbPacket
            {
                CardId = buff.CardId,
                IsActivated = true,
                RemainingTime = (int)((buff.ExpiresAt - now).TotalMilliseconds / 100)
            });
        }
    }

    public async Task RemoveAsync(IAliveEntity target, short cardId)
    {
        var buffs = target.BuffState();
        if (buffs != null && buffs.TryRemove(cardId, out var removed))
        {
            await SendIconRemovalAsync(target, removed);
        }
    }

    public async Task RemoveEffectAsync(IAliveEntity target, BCardEffect effect)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            if (buff.BCards.Any(b => b.Effect() == effect) && buffs.TryRemove(cardId, out var removed))
            {
                await SendIconRemovalAsync(target, removed);
            }
        }
    }

    public Task RemoveBadAsync(IAliveEntity target, byte maxLevel) => RemoveUpToLevelAsync(target, BuffType.Bad, maxLevel);

    public async Task ShakeOffDebuffAsync(IAliveEntity target)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        foreach (var bCard in GetActiveBuffs(target).SelectMany(b => b.BCards)
                     .Where(b => b.Effect() == BCardEffect.SummonedMonsterAttackRemoveDebuffOnHitChance).ToList())
        {
            if (!randomProvider.RollsPercent(bCard.SecondData))
            {
                continue;
            }

            var removable = buffs
                .Where(b => b.Value.BuffType == BuffType.Bad && b.Value.ExpiresAt > now
                    && cardCatalog.GetCard(b.Key) is { } card && card.Level <= bCard.FirstData)
                .Select(b => b.Key)
                .ToList();
            if (removable.Count > 0 && buffs.TryRemove(removable[randomProvider.Next(0, removable.Count)], out var removed))
            {
                await SendIconRemovalAsync(target, removed);
            }
        }
    }

    // Type 131 subtype 5: up to count debuffs at or below maxLevel, picked at random.
    private async Task RemoveSomeBadAsync(IAliveEntity target, int count, int maxLevel)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        var removable = buffs
            .Where(b => b.Value.BuffType == BuffType.Bad && cardCatalog.GetCard(b.Key) is { } card && card.Level <= maxLevel)
            .Select(b => b.Key)
            .ToList();
        for (var removed = 0; removed < count && removable.Count > 0; removed++)
        {
            var cardId = removable[randomProvider.Next(0, removable.Count)];
            removable.Remove(cardId);
            if (buffs.TryRemove(cardId, out var buff))
            {
                await SendIconRemovalAsync(target, buff);
            }
        }
    }

    private Task RemoveUpToLevelAsync(IAliveEntity target, BuffType buffType, int maxLevel) =>
        RemoveWhereAsync(target, (buff, card) =>
            buff.BuffType == buffType && !(buff.Static && buffType == BuffType.Good) && card.Level <= maxLevel);

    private async Task RemoveWhereAsync(IAliveEntity target, Func<BuffInstance, CardDto, bool> removes)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            if (cardCatalog.GetCard(cardId) is { } card && removes(buff, card)
                && buffs.TryRemove(cardId, out var removed))
            {
                await SendIconRemovalAsync(target, removed);
            }
        }
    }

    // Effects that strip cards off the entity they land on, whether a skill casts them or a card carries them.
    // A skill's effect lands either on its caster or on its targets, never on both.
    private async Task CleanseAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards, bool onCaster = false)
    {
        foreach (var bCard in bCards)
        {
            if (bCard.AppliesToCaster != onCaster)
            {
                continue;
            }

            switch (bCard.Effect())
            {
                case BCardEffect.LightAndShadowRemoveBadEffects:
                    await RemoveUpToLevelAsync(target, BuffType.Bad, bCard.FirstData);
                    break;
                case BCardEffect.LightAndShadowRemoveGoodEffects:
                    await RemoveUpToLevelAsync(target, BuffType.Good, bCard.FirstData);
                    break;
                case BCardEffect.SpecialisationBuffResistanceRemoveBadEffects when randomProvider.RollsPercent(bCard.FirstData):
                    await RemoveUpToLevelAsync(target, BuffType.Bad, bCard.SecondData);
                    break;
                case BCardEffect.SpecialisationBuffResistanceRemoveBuffBelowLevel when randomProvider.RollsPercent(bCard.FirstData):
                    await RemoveUpToLevelAsync(target, BuffType.Good, bCard.SecondData - 1);
                    break;
                case BCardEffect.BuffCancelGroupOfEffects:
                    await RemoveWhereAsync(target, (buff, card) =>
                        !buff.Static && card.GroupId == bCard.FirstData && card.Level <= bCard.SecondData);
                    break;
                case BCardEffect.RemoveDebuffsUpToLevel:
                    await RemoveSomeBadAsync(target, bCard.FirstData, bCard.SecondData);
                    break;
                // Every skill carrying it has 3 as its first value, which nothing explains yet.
                case BCardEffect.BuffCounteractPoison:
                    await RemoveWhereAsync(target, (buff, card) =>
                        buff.BuffType == BuffType.Bad && card.Kind == CardKind.Toxic && card.Level <= bCard.SecondData);
                    break;
            }
        }
    }

    public Task ClearAsync(IAliveEntity target) => RemoveAllAsync(target, null);

    public Task LiftAllAsync(IAliveEntity target) => RemoveAllAsync(target, Game18NConstString.BuffLifted);

    private async Task RemoveAllAsync(IAliveEntity target, Game18NConstString? line)
    {
        var buffs = target.BuffState();
        if (buffs == null || buffs.IsEmpty)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            if (!buff.Static && buffs.TryRemove(cardId, out var removed))
            {
                if (line is { } message)
                {
                    await AnnounceAsync(target, removed, message);
                }

                await SendIconRemovalAsync(target, removed, announce: false);
            }
        }
    }

    // The client keeps a greyed icon on bf_e; a bf with no duration left is what takes it down.
    // Cards cleared by a death go without a line.
    private async Task SendIconRemovalAsync(IAliveEntity target, BuffInstance buff, bool announce = true)
    {
        if (target.MapInstance != null && target.GenerateShadow(buff, false) is { } shadow)
        {
            await target.MapInstance.SendPacketAsync(shadow);
        }

        if (announce)
        {
            await AnnounceAsync(target, buff, Game18NConstString.LostSideEffect);
        }

        await NotifyMovementAsync(target, buff);
        await SendIconPacketRemovalAsync(target, buff);
    }

    // Only the bearer reads which card started or ended, and only for a card with a bf icon.
    private static Task AnnounceAsync(IAliveEntity target, BuffInstance buff, Game18NConstString message) =>
        target is PlayerComponentBundle player && !buff.Static
            ? player.SendPacketAsync(player.GenerateSayi(SayColorType.WhiteTimeout, message, CardArgument, buff.CardId.ToString()))
            : Task.CompletedTask;

    private static async Task SendIconPacketRemovalAsync(IAliveEntity target, BuffInstance buff)
    {
        if (buff.Static)
        {
            if (target is PlayerComponentBundle character)
            {
                await character.SendPacketAsync(new VbPacket { CardId = buff.CardId, IsActivated = false });
            }

            return;
        }

        if (target.MapInstance == null)
        {
            return;
        }

        await target.MapInstance.SendPacketAsync(new BfPacket
        {
            VisualType = target.VisualType,
            VisualId = target.VisualId,
            Buff = new BfPacket.BuffElementSubPacket
            {
                ChargeValue = 0,
                BuffId = buff.CardId,
                Duration = 0,
            },
            // A player's card comes down at the bearer's own level, whoever cast it.
            BuffLevel = target is PlayerComponentBundle ? target.Level : buff.CasterLevel ?? 0,
        });
        if (buff.HasLastingEffect)
        {
            await target.MapInstance.SendPacketAsync(target.GenerateBfe(buff.CardId, Duration.Zero));
        }
    }

    public bool HoldsCardAtLeast(IAliveEntity target, short cardId)
    {
        if (cardCatalog.GetCard(cardId) is not { } required)
        {
            return false;
        }

        return GetActiveBuffs(target).Any(buff => buff.CardId == cardId
            || cardCatalog.GetCard(buff.CardId) is { } held && held.GroupId == required.GroupId && held.Level >= required.Level);
    }

    public IReadOnlyCollection<BuffInstance> GetActiveBuffs(IAliveEntity target)
    {
        var buffs = target.BuffState();
        if (buffs == null || buffs.IsEmpty)
        {
            return EmptyBuffs;
        }

        var now = clock.GetCurrentInstant();
        return buffs.Values.Where(b => b.ExpiresAt > now).ToArray();
    }

    public async Task<bool> SpendCooldownFreeUseAsync(IAliveEntity target, IReadOnlySet<short> exceptCards)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        foreach (var (cardId, buff) in buffs)
        {
            var uses = buff.BCards.Where(b => b.Effect() == BCardEffect.UsesWithoutCooldown).Sum(b => b.FirstData);
            if (buff.ExpiresAt <= now || uses <= buff.CooldownFreeUsesSpent || exceptCards.Contains(cardId)
                || !buffs.TryUpdate(cardId, buff with { CooldownFreeUsesSpent = buff.CooldownFreeUsesSpent + 1 }, buff))
            {
                continue;
            }

            if (buff.CooldownFreeUsesSpent + 1 >= uses)
            {
                await RemoveAsync(target, cardId);
            }

            return true;
        }

        return false;
    }

    public bool HasBuff(IAliveEntity target, short cardId)
    {
        var buffs = target.BuffState();
        return buffs != null && buffs.ContainsKey(cardId);
    }

    public bool HasEffect(IAliveEntity target, BCardEffect effect)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        foreach (var buff in buffs.Values)
        {
            if (buff.ExpiresAt <= now)
            {
                continue;
            }

            foreach (var bCard in buff.BCards)
            {
                if (bCard.Effect() == effect)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public async Task<IReadOnlyList<BuffInstance>> TickAsync(IAliveEntity target)
    {
        var buffs = target.BuffState();
        if (buffs == null || buffs.IsEmpty)
        {
            return EmptyExpired;
        }

        var now = clock.GetCurrentInstant();
        var expired = new List<BuffInstance>();
        foreach (var kvp in buffs)
        {
            if (kvp.Value.ExpiresAt <= now && buffs.TryRemove(kvp.Key, out var removed))
            {
                expired.Add(removed);
            }
        }

        foreach (var buff in expired)
        {
            if (buff.Static && target is PlayerComponentBundle bearer)
            {
                await bearer.SendPacketAsync(bearer.GenerateSayi(SayColorType.Red, Game18NConstString.EffectTimedOut));
            }

            await SendIconRemovalAsync(target, buff);
            await ApplyTimeoutBuffAsync(target, buff);
            if (target is PlayerComponentBundle player)
            {
                await gameEvents.RaiseAsync(new BuffExpiredEvent(player, buff.CardId));
            }
        }

        await PulseAsync(target, buffs, now);
        await PulseAurasAsync(target, buffs, now);

        return expired;
    }

    // Area damage follows the rule of periodic damage: it never takes the last hit point.
    private async Task PulseAurasAsync(IAliveEntity bearer, ConcurrentDictionary<short, BuffInstance> buffs, Instant now)
    {
        foreach (var (cardId, buff) in buffs)
        {
            if (buff.ExpiresAt <= now || !buff.BCards.Any(BuffInstance.IsAura) || !buff.AuraDue(now)
                || !buffs.TryUpdate(cardId, buff with { AuraPulsedUntil = now }, buff)
                || !bearer.IsAlive || bearer.MapInstance is not { } map)
            {
                continue;
            }

            foreach (var bCard in buff.BCards)
            {
                var effect = bCard.Effect();
                if (effect == BCardEffect.AreaDamageEachSecond)
                {
                    foreach (var target in targetResolver.ResolveAround(bearer, map, bCard.FirstData))
                    {
                        var hp = Math.Max(Math.Min(1, target.Hp), target.Hp - bCard.SecondData);
                        if (hp != target.Hp)
                        {
                            var hpChange = hp - target.Hp;
                            target.Hp = hp;
                            await ShowVitalsAsync(target, hpChange);
                        }
                    }
                }
                else if (effect is BCardEffect.AreaBuffEachSecond or BCardEffect.AreaBuffOnAlliesEachSecond
                    && cardCatalog.GetCard((short)bCard.SecondData) is { } card)
                {
                    var targets = effect == BCardEffect.AreaBuffEachSecond
                        ? targetResolver.ResolveAround(bearer, map, bCard.FirstData)
                        : targetResolver.ResolveAlliesAround(bearer, map, bCard.FirstData);
                    foreach (var target in targets)
                    {
                        if (!await ResistsAsync(target, card))
                        {
                            await ApplyAsync(target, card, cardCatalog.GetCardBCards(card.CardId), bearer);
                        }
                    }
                }
            }
        }
    }

    // Periodic damage never takes the last hit point, so it never kills and never awards a kill.
    // A fixed amount that scales with a level scales with the level of whoever applied the card.
    // A drain takes from the bearer and gives what it took to whoever applied the card.
    private async Task PulseAsync(IAliveEntity target, ConcurrentDictionary<short, BuffInstance> buffs, Instant now)
    {
        long hpGainPercent = 0, hpLossPercent = 0, mpGainPercent = 0, mpLossPercent = 0;
        long hpGainFixed = 0, hpLossFixed = 0, mpGainFixed = 0, mpLossFixed = 0;
        // HP loss from side effects that fire once, kept out of the 61/21 and 61/22 scaling.
        long oneOffHpLossPercent = 0, oneOffHpLossFixed = 0;
        double oneOffHpLeftKept = 1;
        var oneOff = false;
        // Shares of what is lost or left compound over several due intervals.
        double hpLostKept = 1, hpLeftKept = 1, mpLostKept = 1, mpLeftKept = 1;
        List<(IAliveEntity? Caster, long Hp, long Mp)>? drains = null;
        List<int>? mpLosses = null;
        List<BuffInstance>? startedSideEffects = null;
        var debuffs = buffs.Values.Count(b => b.BuffType == BuffType.Bad && b.ExpiresAt > now);
        List<(BCardDto BCard, long Times)>? spreads = null;
        List<(BuffInstance Buff, BCardDto BCard, long Times)>? cardChances = null;
        foreach (var (cardId, buff) in buffs)
        {
            if (buff.ExpiresAt <= now || buff.PulsedUntil >= now)
            {
                continue;
            }

            long drainedHp = 0, drainedMp = 0;
            var activated = buff.SideEffectsDue(now) ? buff.PendingSideEffects : [];
            foreach (var bCard in buff.BCards)
            {
                Accumulate(bCard, buff.PulsesDue(bCard, now));
            }

            var lossPercentBefore = hpLossPercent;
            var lossFixedBefore = hpLossFixed;
            oneOff = true;
            foreach (var bCard in activated)
            {
                Accumulate(bCard, bCard.ThirdData <= 0 ? 1 : 0);
            }

            oneOff = false;

            oneOffHpLossPercent += hpLossPercent - lossPercentBefore;
            oneOffHpLossFixed += hpLossFixed - lossFixedBefore;

            if (drainedHp > 0 || drainedMp > 0)
            {
                (drains ??= []).Add((buff.Caster, drainedHp, drainedMp));
            }

            if (activated.Count == 0)
            {
                buffs.TryUpdate(cardId, buff with { PulsedUntil = now }, buff);
                continue;
            }

            var withSideEffects = buff with { PulsedUntil = now, BCards = [.. buff.BCards, .. activated], PendingSideEffects = [] };
            if (buffs.TryUpdate(cardId, withSideEffects, buff))
            {
                (startedSideEffects ??= []).Add(withSideEffects);
            }

            void Accumulate(BCardDto bCard, long times)
            {
                if (times <= 0)
                {
                    return;
                }

                var amount = times * BattleStatsProvider.ScaleByLevel(bCard, target.Level);
                var fixedAmount = times * BattleStatsProvider.ScaleByLevel(bCard, buff.CasterLevel ?? target.Level);
                switch (bCard.Effect())
                {
                    case BCardEffect.RecoveryAndDamagePercentHpRecovered: hpGainPercent += amount; break;
                    case BCardEffect.RecoveryAndDamagePercentHpPerDebuffStackIncreased:
                        hpGainPercent += times * Math.Min((long)bCard.FirstData * debuffs, bCard.SecondData);
                        break;
                    case BCardEffect.RecoveryAndDamagePercentHpReduced: hpLossPercent += amount; break;
                    case BCardEffect.RecoveryAndDamagePercentMpRecovered: mpGainPercent += amount; break;
                    case BCardEffect.RecoveryAndDamagePercentMpReduced: mpLossPercent += amount; break;
                    case BCardEffect.HealingBurningAndCastingRestoreHp: hpGainFixed += fixedAmount; break;
                    case BCardEffect.HealingBurningAndCastingDecreaseHp: hpLossFixed += fixedAmount; break;
                    case BCardEffect.HealingBurningAndCastingRestoreMp: mpGainFixed += fixedAmount; break;
                    case BCardEffect.HealingBurningAndCastingDecreaseMp: mpLossFixed += fixedAmount; break;
                    case BCardEffect.HpmpHpRestored: hpGainFixed += fixedAmount; break;
                    case BCardEffect.TeamArenaBuffRestoreHpPercent: hpGainFixed += times * Math.Max((long)target.MaxHp * bCard.FirstData / 100, bCard.SecondData); break;
                    case BCardEffect.TeamArenaBuffRestoreMpPercent: mpGainFixed += times * Math.Max((long)target.MaxMp * bCard.FirstData / 100, bCard.SecondData); break;
                    case BCardEffect.HpmpHpReduced: hpLossFixed += fixedAmount; break;
                    case BCardEffect.HpmpMpRestored: mpGainFixed += fixedAmount; break;
                    case BCardEffect.HpmpMpReduced: mpLossFixed += fixedAmount; break;
                    case BCardEffect.HpmpRestoreDecreasedHp: hpLostKept *= Kept(BattleStatsProvider.ScaleByLevel(bCard, target.Level), times); break;
                    case BCardEffect.HpmpDecreaseRemainingHp:
                        var leftKept = Kept(BattleStatsProvider.ScaleByLevel(bCard, target.Level), times);
                        if (oneOff)
                        {
                            oneOffHpLeftKept *= leftKept;
                        }
                        else
                        {
                            hpLeftKept *= leftKept;
                        }

                        break;
                    case BCardEffect.HpmpRestoreDecreasedMp: mpLostKept *= Kept(BattleStatsProvider.ScaleByLevel(bCard, target.Level), times); break;
                    case BCardEffect.HpmpDecreaseRemainingMp: mpLeftKept *= Kept(BattleStatsProvider.ScaleByLevel(bCard, target.Level), times); break;
                    case BCardEffect.DrainTransferEnemyHp: drainedHp += fixedAmount; break;
                    case var spread when IsSpread(spread): (spreads ??= []).Add((bCard, times)); break;
                    case var chance when IsCardChance(chance): (cardChances ??= []).Add((buff, bCard, times)); break;
                    case BCardEffect.DrainAndStealLeechEnemyMp: drainedMp += Successes(times, bCard.FirstData) * bCard.SecondData; break;
                    case BCardEffect.ReflectionRemainingMpLostChance:
                        for (var i = Successes(times, bCard.FirstData); i > 0; i--)
                        {
                            (mpLosses ??= []).Add(bCard.SecondData);
                        }

                        break;
                }
            }
        }

        foreach (var (bCard, times) in spreads ?? [])
        {
            await SpreadAsync(target, bCard, times);
        }

        foreach (var (source, bCard, times) in cardChances ?? [])
        {
            await CauseOrRemoveCardAsync(target, source, bCard, times);
        }

        foreach (var started in startedSideEffects ?? [])
        {
            await NotifyMovementAsync(target, started);
            await AnnounceAsync(target, started, Game18NConstString.SideEffectStarted);
            if (target.MapInstance != null && target.GenerateShadow(started, true) is { } shadow)
            {
                await target.MapInstance.SendPacketAsync(shadow);
            }
        }

        if ((hpGainPercent == 0 && hpLossPercent == 0 && mpGainPercent == 0 && mpLossPercent == 0
                && hpGainFixed == 0 && hpLossFixed == 0 && mpGainFixed == 0 && mpLossFixed == 0
                && hpLostKept == 1 && hpLeftKept == 1 && oneOffHpLeftKept == 1 && mpLostKept == 1 && mpLeftKept == 1
                && drains == null && mpLosses == null)
            || !target.IsAlive)
        {
            return;
        }

        var noHpLoss = HasEffect(target, BCardEffect.TimeCircleSkillsDisableHpConsumption);
        var noMpLoss = HasEffect(target, BCardEffect.TimeCircleSkillsDisableMpConsumption);
        var hpGain = BlocksHpRecovery(target) ? 0
            : target.MaxHp * hpGainPercent / 100 + hpGainFixed + (long)Math.Round((target.MaxHp - target.Hp) * (1 - hpLostKept));
        var oneOffHpLoss = target.MaxHp * oneOffHpLossPercent / 100 + oneOffHpLossFixed + (long)Math.Round(target.Hp * hpLeftKept * (1 - oneOffHpLeftKept));
        var hpLoss = noHpLoss ? 0 : target.MaxHp * hpLossPercent / 100 + hpLossFixed + (long)Math.Round(target.Hp * (1 - hpLeftKept))
            - target.MaxHp * oneOffHpLossPercent / 100 - oneOffHpLossFixed;
        // 61/21 and 61/22: the bearer's damage over time grows or shrinks with each debuff it bears.
        var debuffDamagePercent = buffs.Values.Where(b => b.ExpiresAt > now).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.DebuffDamagePerStackIncreased => Math.Min((long)b.FirstData * debuffs, b.SecondData),
            BCardEffect.DebuffDamagePerStackReduced => -Math.Min((long)b.FirstData * debuffs, b.SecondData),
            _ => 0,
        });
        hpLoss = noHpLoss ? 0 : Math.Max(0, hpLoss * (100 + debuffDamagePercent) / 100) + oneOffHpLoss;
        var mpGain = BlocksMpRecovery(target) ? 0
            : target.MaxMp * mpGainPercent / 100 + mpGainFixed + (long)Math.Round((target.MaxMp - target.Mp) * (1 - mpLostKept));
        var mpLoss = noMpLoss ? 0 : target.MaxMp * mpLossPercent / 100 + mpLossFixed + (long)Math.Round(target.Mp * (1 - mpLeftKept));
        var hp = (int)Math.Clamp(target.Hp + hpGain - hpLoss, Math.Min(1, target.Hp), target.MaxHp);
        var mp = (int)Math.Clamp(target.Mp + mpGain - mpLoss, 0, target.MaxMp);
        List<(IAliveEntity Caster, int Hp, int Mp)>? gains = null;
        foreach (var (caster, drainHp, drainMp) in drains ?? [])
        {
            var takenHp = (int)Math.Max(0, Math.Min(drainHp, hp - 1));
            var takenMp = (int)Math.Min(drainMp, mp);
            if (noHpLoss)
            {
                takenHp = 0;
            }

            if (noMpLoss)
            {
                takenMp = 0;
            }

            hp -= takenHp;
            mp -= takenMp;
            if (caster != null && target.MapInstance is { } map && IsOn(caster, map))
            {
                (gains ??= []).Add((caster, takenHp, takenMp));
            }
        }

        foreach (var percent in (noMpLoss ? null : mpLosses) ?? [])
        {
            mp -= mp * Math.Clamp(percent, 0, 100) / 100;
        }

        var hpChange = hp - target.Hp;
        var mpRanOut = target.Mp > 0 && mp == 0;
        if (hpChange != 0 || mp != target.Mp)
        {
            target.Hp = hp;
            target.Mp = mp;
            await ShowVitalsAsync(target, hpChange);
        }

        if (mpRanOut)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }

        foreach (var (caster, gainedHp, gainedMp) in gains ?? [])
        {
            await GiveAsync(caster, gainedHp, gainedMp);
        }
    }

    private int Held(IAliveEntity target, int current, int next, BCardEffect noLoss, bool noGain) =>
        next < current && HasEffect(target, noLoss) || next > current && noGain ? current : next;

    // Type 57 subtype 42 holds both bars the way the Time Circle's two cards hold one each.
    private bool BlocksHpRecovery(IAliveEntity target) =>
        HasEffect(target, BCardEffect.TimeCircleSkillsDisableHpRecovery) || HasEffect(target, BCardEffect.SummonedMonsterAttackNoHpMpRecovery);

    private bool BlocksMpRecovery(IAliveEntity target) =>
        HasEffect(target, BCardEffect.TimeCircleSkillsDisableMpRecovery) || HasEffect(target, BCardEffect.SummonedMonsterAttackNoHpMpRecovery);

    private async Task GiveAsync(IAliveEntity entity, int hp, int mp)
    {
        if (!entity.IsAlive)
        {
            return;
        }

        var newHp = Held(entity, entity.Hp, Math.Min(entity.MaxHp, entity.Hp + hp),
            BCardEffect.TimeCircleSkillsDisableHpConsumption, BlocksHpRecovery(entity));
        var newMp = Held(entity, entity.Mp, Math.Min(entity.MaxMp, entity.Mp + mp),
            BCardEffect.TimeCircleSkillsDisableMpConsumption, BlocksMpRecovery(entity));
        var hpChange = newHp - entity.Hp;
        if (hpChange == 0 && newMp == entity.Mp)
        {
            return;
        }

        entity.Hp = newHp;
        entity.Mp = newMp;
        await ShowVitalsAsync(entity, hpChange);
    }

    // Only an entity on the bearer's map is changed from the pulse: that map's executor is the one running.
    private static bool IsOn(IAliveEntity entity, MapInstance map) => entity switch
    {
        PlayerComponentBundle { At: var (playerEntity, world) } => world == map.EcsWorld && world.IsAlive(playerEntity),
        MonsterComponentBundle m => m.World == map.EcsWorld && map.EcsWorld.IsAlive(m.Entity),
        NpcComponentBundle n => n.World == map.EcsWorld && map.EcsWorld.IsAlive(n.Entity),
        MateComponentBundle mate => mate.World == map.EcsWorld && map.EcsWorld.IsAlive(mate.Entity),
        _ => false,
    };

    private static double Kept(long percent, long times) =>
        Math.Pow(1 - Math.Clamp(percent, 0, 100) / 100.0, times);

    private long Successes(long times, int percent)
    {
        long successes = 0;
        for (var i = 0; i < times; i++)
        {
            if (randomProvider.RollsPercent(percent))
            {
                successes++;
            }
        }

        return successes;
    }

    public Task ApplyCastingEffectsAsync(IAliveEntity caster, int mpSpent = 0, bool attackSkill = false) => caster.OnMapAsync(async () =>
    {
        long loss = 0;
        foreach (var buff in GetActiveBuffs(caster))
        {
            foreach (var bCard in buff.BCards)
            {
                if (bCard.Effect() == BCardEffect.HealingBurningAndCastingDecreaseHpWhenCasting)
                {
                    loss += BattleStatsProvider.ScaleByLevel(bCard, buff.CasterLevel ?? caster.Level);
                }
                else if (bCard.Effect() == BCardEffect.HealingBurningAndCastingHpDecreasedByConsumingMp)
                {
                    loss += (long)mpSpent * bCard.FirstData / 100;
                }
                else if (attackSkill && bCard.Effect() == BCardEffect.FourthGlacernonFamilyRaidHpCostOnAttackSkill)
                {
                    loss += (long)caster.Hp * bCard.FirstData / 100;
                }
            }
        }

        if (loss == 0 || !caster.IsAlive || HasEffect(caster, BCardEffect.TimeCircleSkillsDisableHpConsumption))
        {
            return;
        }

        var hp = (int)Math.Max(Math.Min(1, caster.Hp), caster.Hp - loss);
        var hpChange = hp - caster.Hp;
        if (hpChange == 0)
        {
            return;
        }

        caster.Hp = hp;
        await ShowVitalsAsync(caster, hpChange);
    });

    public Task ApplyOnceAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards) => target.OnMapAsync(async () =>
    {
        if (!target.IsAlive)
        {
            return;
        }

        long hpChange = 0, mpChange = 0;
        foreach (var bCard in bCards)
        {
            var amount = BattleStatsProvider.ScaleByLevel(bCard, target.Level);
            switch (bCard.Effect())
            {
                case BCardEffect.RecoveryAndDamagePercentHpRecovered: hpChange += target.MaxHp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentHpReduced: hpChange -= target.MaxHp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentMpRecovered: mpChange += target.MaxMp * amount / 100; break;
                case BCardEffect.RecoveryAndDamagePercentMpReduced: mpChange -= target.MaxMp * amount / 100; break;
                case BCardEffect.HealingBurningAndCastingRestoreHp: hpChange += amount; break;
                case BCardEffect.HealingBurningAndCastingDecreaseHp: hpChange -= amount; break;
                case BCardEffect.HealingBurningAndCastingRestoreMp: mpChange += amount; break;
                case BCardEffect.HealingBurningAndCastingDecreaseMp: mpChange -= amount; break;
            }
        }

        var hp = (int)Math.Clamp(target.Hp + hpChange, Math.Min(1, target.Hp), target.MaxHp);
        var mp = (int)Math.Clamp(target.Mp + mpChange, 0, target.MaxMp);
        if (hp == target.Hp && mp == target.Mp)
        {
            return;
        }

        var shownHpChange = hp - target.Hp;
        target.Hp = hp;
        target.Mp = mp;
        await ShowVitalsAsync(target, shownHpChange);
    });

    private static async Task ShowVitalsAsync(IAliveEntity entity, int hpChange)
    {
        if (entity is PlayerComponentBundle player)
        {
            await player.SendPacketAsync(player.GenerateStat());
        }

        if (entity.MapInstance != null)
        {
            await ShowHpChangeAsync(entity, entity.MapInstance, hpChange);
            await entity.MapInstance.SendPacketAsync(entity.GenerateStatInfo());
        }
    }

    // The number floats over the target for everyone on the map; MP has no such number.
    private static Task ShowHpChangeAsync(IAliveEntity target, MapInstance map, int hpChange)
    {
        if (hpChange == 0)
        {
            return Task.CompletedTask;
        }

        return hpChange > 0
            ? map.SendPacketAsync(new RcPacket
            {
                VisualType = target.VisualType,
                VisualId = target.VisualId,
                HealAmount = hpChange,
                Unknown = 0
            })
            : map.SendPacketAsync(new DmPacket
            {
                VisualType = target.VisualType,
                VisualId = target.VisualId,
                Damages = -hpChange,
                DamageType = DamagePacketType.Damage
            });
    }

    // BuffStateComponent lives on the target's ECS world; walking through the bundle
    // gets us its dictionary handle without copying. Returning null means the entity
    // has no buff state (e.g. map items) — caller treats as "no buffs".
    public Task InflictCardsAsync(IAliveEntity target, IAliveEntity? caster,
        IReadOnlyList<BCardDto> skillBCards) => InflictAsync(target, caster, skillBCards, onCaster: false);

    public Task InflictCasterCardsAsync(IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards) =>
        InflictAsync(caster, caster, skillBCards, onCaster: true);

    private async Task InflictAsync(IAliveEntity target, IAliveEntity? caster, IReadOnlyList<BCardDto> skillBCards,
        bool onCaster)
    {
        await CleanseAsync(target, skillBCards, onCaster);
        for (var i = 0; i < skillBCards.Count; i++)
        {
            var bCard = skillBCards[i];
            var effect = bCard.Effect();
            if (bCard.AppliesToCaster != onCaster
                || effect is not (BCardEffect.BuffChanceCausing or BCardEffect.BuffChanceRemoving or BCardEffect.MeditationSkillSacrifice
                    or BCardEffect.TriggerOnSelfAndOwnerChance or BCardEffect.InflictByCurrentHpChance
                    or BCardEffect.InflictByMissingHpChance or BCardEffect.TauntSkillTauntWhenKnockdown
                    or BCardEffect.TauntSkillTauntWhenNormal))
            {
                continue;
            }

            // Sacrifice's own card goes to whoever casts it: they take the blows meant for its target.
            var recipient = effect == BCardEffect.MeditationSkillSacrifice ? caster : target;
            if (recipient == null || !randomProvider.RollsPercent(Chance(bCard, effect, recipient)))
            {
                continue;
            }

            var cardId = (short)bCard.SecondData;
            if (effect == BCardEffect.BuffChanceRemoving)
            {
                await RemoveAsync(recipient, cardId);
                continue;
            }

            var card = cardCatalog.GetCard(cardId);
            if (card == null || await ResistsAsync(recipient, card))
            {
                continue;
            }

            await ApplyAsync(recipient, card, cardCatalog.GetCardBCards(cardId), caster);
        }
    }

    private static bool IsSpread(BCardEffect effect) => effect is BCardEffect.ApplyToAllianceChance
        or BCardEffect.RemoveFromAllianceChance or BCardEffect.ApplyToNearbyAllyChance or BCardEffect.RemoveFromNearbyAllyChance;

    // Type 86 subtypes 2 and 5: each ally within 5 cells, or one ally within 2 cells, rolls to receive or
    // lose the named card.
    private async Task SpreadAsync(IAliveEntity bearer, BCardDto bCard, long times)
    {
        var effect = bCard.Effect();
        var toAll = effect is BCardEffect.ApplyToAllianceChance or BCardEffect.RemoveFromAllianceChance;
        if (!bearer.IsAlive || bearer.MapInstance is not { } map
            || cardCatalog.GetCard((short)bCard.SecondData) is not { } card)
        {
            return;
        }

        var allies = targetResolver.ResolveAlliesAround(bearer, map, toAll ? AllianceRange : NearbyAllyRange);
        if (allies.Count == 0)
        {
            return;
        }

        for (var interval = 0; interval < times; interval++)
        {
            var reached = toAll ? allies : [allies[randomProvider.Next(0, allies.Count)]];
            foreach (var ally in reached)
            {
                if (!randomProvider.RollsPercent(bCard.FirstData))
                {
                    continue;
                }

                if (effect is BCardEffect.ApplyToAllianceChance or BCardEffect.ApplyToNearbyAllyChance)
                {
                    // An ally already holding the card is skipped, so a card that spreads itself cannot bounce back.
                    if (GetActiveBuffs(ally).All(b => b.CardId != card.CardId) && !await ResistsAsync(ally, card))
                    {
                        await ApplyAsync(ally, card, cardCatalog.GetCardBCards(card.CardId), bearer);
                    }
                }
                else
                {
                    await RemoveAsync(ally, card.CardId);
                }
            }
        }
    }

    private static bool IsCardChance(BCardEffect effect) => effect is BCardEffect.BuffChanceCausing or BCardEffect.BuffChanceRemoving;

    // Type 25 subtypes 1 and 3 on a card: its bearer rolls to receive or lose the named card. A card never names itself.
    private async Task CauseOrRemoveCardAsync(IAliveEntity bearer, BuffInstance source, BCardDto bCard, long times)
    {
        var cardId = (short)bCard.SecondData;
        if (cardId == source.CardId)
        {
            return;
        }

        for (var interval = 0; interval < times && bearer.IsAlive; interval++)
        {
            if (!randomProvider.RollsPercent(bCard.FirstData))
            {
                continue;
            }

            if (bCard.Effect() == BCardEffect.BuffChanceRemoving)
            {
                await RemoveAsync(bearer, cardId);
                continue;
            }

            if (cardCatalog.GetCard(cardId) is { } card && !await ResistsAsync(bearer, card))
            {
                await ApplyAsync(bearer, card, cardCatalog.GetCardBCards(cardId), source.Caster);
            }
        }
    }

    private async Task<bool> ResistsAsync(IAliveEntity target, CardDto card)
    {
        if (card.BuffType == BuffType.Good)
        {
            return GetActiveBuffs(target).SelectMany(buff => buff.BCards).Any(bCard =>
                bCard.Effect() is BCardEffect.NegateGoodEffect or BCardEffect.AngerSkillBlockGoodEffect
                && card.Level < bCard.SecondData && randomProvider.RollsPercent(bCard.FirstData));
        }

        if (card.BuffType != BuffType.Bad)
        {
            return false;
        }

        if (target is INonPlayableEntity { NpcMonster.CantDebuff: true })
        {
            return true;
        }

        if (await BlockBadEffectAsync(target, card))
        {
            return true;
        }

        var modifier = debuffResistanceService.ChanceModifier(target, card, GetActiveBuffs(target));
        return modifier < 0 && !randomProvider.RollsPercent(100 + modifier);
    }

    // Type 86 subtype 4: the card turns away FirstData bad effects up to level SecondData, then ends.
    private async Task<bool> BlockBadEffectAsync(IAliveEntity target, CardDto card)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return false;
        }

        foreach (var (cardId, buff) in buffs)
        {
            var block = buff.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.BlockBadEffects && card.Level <= b.SecondData);
            if (block == null || buff.BadEffectsBlocked >= block.FirstData
                || !buffs.TryUpdate(cardId, buff with { BadEffectsBlocked = buff.BadEffectsBlocked + 1 }, buff))
            {
                continue;
            }

            if (buff.BadEffectsBlocked + 1 >= block.FirstData)
            {
                await RemoveAsync(target, cardId);
            }

            return true;
        }

        return false;
    }

    // Type 61 subtypes 41 and 42: the card named in SecondData ends once its bearer has been hit FirstData
    // times, or has lost FirstData HP to hits.
    public async Task CountHitTakenAsync(IAliveEntity target, int damage)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            if (!buff.BCards.Any(b => b.Effect() is BCardEffect.BuffEndsAfterHitCount or BCardEffect.BuffEndsAfterDamageTaken))
            {
                continue;
            }

            var counted = buff with { HitsTaken = buff.HitsTaken + 1, DamageTaken = buff.DamageTaken + damage };
            if (!buffs.TryUpdate(cardId, counted, buff))
            {
                continue;
            }

            foreach (var bCard in counted.BCards)
            {
                var reached = bCard.Effect() switch
                {
                    BCardEffect.BuffEndsAfterHitCount => counted.HitsTaken >= bCard.FirstData,
                    BCardEffect.BuffEndsAfterDamageTaken => counted.DamageTaken >= bCard.FirstData,
                    _ => false,
                };
                if (reached)
                {
                    await RemoveAsync(target, (short)bCard.SecondData);
                }
            }
        }
    }

    public async Task CountAttackMadeAsync(IAliveEntity attacker)
    {
        var buffs = attacker.BuffState();
        if (buffs == null)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            var limits = buff.BCards.Where(b => b.Effect() == BCardEffect.SpecialDamageAndExplosionsEffectEndsAfterAttacks).ToList();
            if (limits.Count == 0)
            {
                continue;
            }

            var counted = buff with { AttacksMade = buff.AttacksMade + 1 };
            if (!buffs.TryUpdate(cardId, counted, buff))
            {
                continue;
            }

            foreach (var limit in limits.Where(l => counted.AttacksMade >= l.FirstData))
            {
                await RemoveAsync(attacker, (short)limit.SecondData);
            }
        }
    }

    public async Task ApplyKillerHpCardsAsync(IAliveEntity victim, IAliveEntity killer)
    {
        var percent = GetActiveBuffs(victim).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.SniperAttackKillerHpIncreasing => b.FirstData,
            BCardEffect.SniperAttackKillerHpReducing => -b.FirstData,
            _ => 0,
        });
        if (percent == 0 || !killer.IsAlive)
        {
            return;
        }

        var missing = Math.Max(0, killer.MaxHp - killer.Hp);
        var hp = (int)Math.Clamp(killer.Hp + (long)missing * percent / 100, 1, killer.MaxHp);
        var hpChange = hp - killer.Hp;
        if (hpChange == 0)
        {
            return;
        }

        killer.Hp = hp;
        await ShowVitalsAsync(killer, hpChange);
    }

    private async Task ApplyTimeoutBuffAsync(IAliveEntity target, BuffInstance expired)
    {
        var card = cardCatalog.GetCard(expired.CardId);
        if (card == null || card.TimeoutBuff == 0 || !randomProvider.RollsPercent(card.TimeoutBuffChance))
        {
            return;
        }

        var followUp = cardCatalog.GetCard(card.TimeoutBuff);
        if (followUp == null || await ResistsAsync(target, followUp))
        {
            return;
        }

        await ApplyAsync(target, followUp, cardCatalog.GetCardBCards(followUp.CardId), expired.Caster);
    }

    private async Task NotifyMovementAsync(IAliveEntity target, BuffInstance buff)
    {
        if (buff.BCards.Any(b => b.Effect() is BCardEffect.SpecialAttackNoAttack or BCardEffect.MoveMovementImpossible
                or BCardEffect.MoveMovementSpeedIncreased or BCardEffect.MoveMovementSpeedDecreased
                or BCardEffect.MoveMoveSpeedIncreased or BCardEffect.MoveMoveSpeedDecreased
                or BCardEffect.RainbowBattleDamageAndSpeedBoost or BCardEffect.RainbowBattleDamageAndSpeedReduced
                or BCardEffect.SpecialActionsHide or BCardEffect.FalconSkillHide))
        {
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(target));
        }

        if (buff.BCards.Any(b => b.Effect() == BCardEffect.IncreaseFairyElement))
        {
            await gameEvents.RaiseAsync(new FairyLookChangedEvent(target));
        }

        if (buff.BCards.Any(b => Hides(b.Effect())))
        {
            await gameEvents.RaiseAsync(new HiddenChangedEvent(target));
        }
    }

    private static bool Hides(BCardEffect effect) => effect is BCardEffect.SpecialActionsHide or BCardEffect.FalconSkillHide;

    // Each BCard with a chance is rolled once when its card lands and stays out of this application if it misses.
    private IReadOnlyList<BCardDto> RollChances(IReadOnlyList<BCardDto> bCards)
    {
        if (!bCards.Any(b => b.Chance is > 0 and < 100))
        {
            return bCards;
        }

        return bCards.Where(b => b.Chance is 0 or >= 100 || randomProvider.RollsPercent(b.Chance)).ToArray();
    }

    // The HP-scaled ones read the target's share of HP: a skill that marks a foe close to death lands
    // more often the more HP the foe is missing.
    // Type 64 subtypes 41 and 42: a taunt lands one card on a knocked-down target (unable to move or
    // attack) and another on a target in a normal state.
    private int Chance(BCardDto bCard, BCardEffect effect, IAliveEntity recipient) => effect switch
    {
        BCardEffect.TauntSkillTauntWhenKnockdown => IsKnockedDown(recipient) ? bCard.FirstData : 0,
        BCardEffect.TauntSkillTauntWhenNormal => IsKnockedDown(recipient) ? 0 : bCard.FirstData,
        BCardEffect.InflictByCurrentHpChance when recipient.MaxHp > 0 => (int)((long)bCard.FirstData * recipient.Hp / recipient.MaxHp),
        BCardEffect.InflictByMissingHpChance when recipient.MaxHp > 0 =>
            (int)((long)bCard.FirstData * (recipient.MaxHp - recipient.Hp) / recipient.MaxHp),
        BCardEffect.InflictByCurrentHpChance or BCardEffect.InflictByMissingHpChance => 0,
        _ => bCard.FirstData,
    };

    private bool IsKnockedDown(IAliveEntity target) =>
        HasEffect(target, BCardEffect.MoveMovementImpossible) && HasEffect(target, BCardEffect.SpecialAttackNoAttack);

    private static BuffType ClassifyBuffType(CardDto card) => card.BuffType;

    // Group 0 holds unrelated cards (the bleedings among them), so only a real family replaces.
    private async Task ReplaceSameGroupAsync(IAliveEntity target, ConcurrentDictionary<short, BuffInstance> buffs, CardDto card)
    {
        if (card.GroupId == 0)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            if (cardId != card.CardId && cardCatalog.GetCard(cardId)?.GroupId == card.GroupId
                && buffs.TryRemove(cardId, out var removed))
            {
                await SendIconRemovalAsync(target, removed);
            }
        }
    }
}
