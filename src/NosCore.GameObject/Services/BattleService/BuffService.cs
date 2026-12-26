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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;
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
    private static readonly Duration Prolongation = Duration.FromSeconds(3);

    private const short HolyTotemMode = 4026;
    private static readonly Duration HolyTotemModeDuration = Duration.FromSeconds(13);

    private static Instant? TotemEnd(IAliveEntity target, short cardId) =>
        cardId == HolyTotemMode && target is MonsterComponentBundle { VNum: MonsterBundleExtensions.HolyTotem }
            ? target.Summon()?.DisappearsAt : null;

    // A card can bring in or take away other cards, so the parts that do take the service they belong to.
    private BuffVitals Vitals => field ??= new(this);

    private BuffReactions Reactions => field ??= new(this, cardCatalog, randomProvider, debuffResistanceService, gameEvents,
        targetResolver, Vitals);

    private BuffPulse Pulse => field ??= new(this, cardCatalog, randomProvider, gameEvents, targetResolver, Reactions, Vitals);

    private static readonly IReadOnlyCollection<BuffInstance> EmptyBuffs = Array.Empty<BuffInstance>();
    private static readonly IReadOnlyList<BuffInstance> EmptyExpired = Array.Empty<BuffInstance>();

    public Task SpreadToAlliesAsync(IAliveEntity bearer, BCardDto bCard) => Reactions.SpreadAsync(bearer, bCard, 1);

    public Task ApplyAsync(IAliveEntity target, CardDto card, IReadOnlyList<BCardDto> bCards, IAliveEntity? caster, int overrideDuration = -1) =>
        ApplyAsync(target, card, bCards, caster, caster?.Level, overrideDuration);

    private async Task ApplyAsync(IAliveEntity target, CardDto card, IReadOnlyList<BCardDto> bCards, IAliveEntity? caster,
        byte? casterLevel, int overrideDuration = -1)
    {
        var buffs = target.BuffState();
        if (buffs == null || HoldsAStrongerCard(buffs, card))
        {
            return;
        }

        bCards = RollChances(bCards);
        if (casterLevel is { } level)
        {
            // Whoever bears the card, its values follow the level it was given with.
            bCards = bCards.AtLevel(level);
        }

        var now = clock.GetCurrentInstant();
        var durationMs = overrideDuration >= 0 ? overrideDuration : card.Duration * 100;
        // The sixth two-second beat comes one second before the totem goes, even when its mode starts a tick late.
        var totemEnd = TotemEnd(target, card.CardId);
        var sideEffects = card.Delay > 0 ? bCards.Where(b => b.IsSideEffect).ToArray() : [];
        // A card with no duration in the data lasts until something removes it.
        var buff = new BuffInstance(
            CardId: card.CardId,
            BuffType: ClassifyBuffType(card),
            Caster: caster,
            StartedAt: totemEnd - HolyTotemModeDuration ?? now,
            ExpiresAt: totemEnd ?? (durationMs == 0 && overrideDuration < 0 ? Instant.MaxValue : now.Plus(Duration.FromMilliseconds(durationMs))),
            BCards: sideEffects.Length == 0 ? bCards : bCards.Except(sideEffects).ToArray())
        {
            Level = card.Level,
            CasterLevel = casterLevel,
            HasLastingEffect = card.HasLastingEffect,
            PendingSideEffects = sideEffects,
            SideEffectsAt = now.Plus(Duration.FromMilliseconds(card.Delay * 100)),
        };

        await Reactions.RaiseLandedAsync(target, bCards);
        await ReplaceSameGroupAsync(target, buffs, card);
        var alreadyRunning = buffs.TryGetValue(card.CardId, out var running) && running.ExpiresAt > now;
        buffs.AddOrUpdate(card.CardId, buff, (_, current) => Refresh(current, buff, now));
        // A new roll can drop an attack or movement block the running application had.
        await BuffChanges.RaiseAsync(gameEvents, target, running is { } previous
            ? buff with { BCards = [.. buff.BCards, .. previous.BCards] }
            : buff);

        // Notify the client so the buff icon appears + the visual effect plays. The
        // client expects duration in deciseconds (same unit as the `bf` packet docs);
        // BuffLevel is the caster's level so the icon shows the effect tier.
        if (target.MapInstance != null && totemEnd == null)
        {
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
                BuffLevel = casterLevel ?? 0,
            });
        }

        if (target.MapInstance != null)
        {
            if (card.EffectId > 0)
            {
                await target.MapInstance.SendPacketAsync(target.GenerateEff(card.EffectId));
            }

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
            await target.AnnounceBuffAsync(buff, Game18NConstString.UnderEffect);
        }

        if (buff.IsPermanent)
        {
            await target.ShowPermanentIconAsync(card.CardId, true);
        }

        await Reactions.ActOnceAsync(target, buff);
    }

    // A card applied again while it still runs keeps pulsing on the rhythm it started with.
    private static BuffInstance Refresh(BuffInstance current, BuffInstance applied, Instant now) =>
        current.ExpiresAt > now && !current.Static
            ? KeepStartedSideEffects(current, applied) with
            {
                StartedAt = current.StartedAt, PulsedUntil = current.PulsedUntil, AuraPulsedUntil = current.AuraPulsedUntil,
            }
            : applied;

    // The lasting side effects of a good card run on when it is applied again. A one-off amount waits its time once more.
    private static BuffInstance KeepStartedSideEffects(BuffInstance current, BuffInstance applied)
    {
        if (applied.BuffType != BuffType.Good)
        {
            return applied;
        }

        var kept = applied.PendingSideEffects
            .Where(b => (b.ThirdData > 0 || !BCardVitals.TryGet(b.Effect(), out _))
                && current.BCards.Any(c => c.IsSideEffect && c.Effect() == b.Effect()))
            .ToList();
        return kept.Count == 0
            ? applied
            : applied with { BCards = [.. applied.BCards, .. kept], PendingSideEffects = applied.PendingSideEffects.Except(kept).ToArray() };
    }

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

        await Reactions.RaiseLandedAsync(target, bCards);
        await ReplaceSameGroupAsync(target, buffs, card);
        buffs.AddOrUpdate(card.CardId, buff, (_, _) => buff);
        await BuffChanges.RaiseAsync(gameEvents, target, buff);
        await target.ShowPermanentIconAsync(card.CardId, true);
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
            await BuffChanges.RaiseAsync(gameEvents, target, applied);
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
                await LiftAsync(target, removed);
            }
        }
    }

    public async Task RemoveSomeBadAsync(IAliveEntity target, int count, int maxLevel)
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
                await LiftAsync(target, buff);
            }
        }
    }

    public Task RemoveUpToLevelAsync(IAliveEntity target, BuffType buffType, int maxLevel) =>
        RemoveWhereAsync(target, (buff, card) =>
            buff.BuffType == buffType && !(buff.Static && buffType == BuffType.Good) && card.Level <= maxLevel);

    public async Task RemoveWhereAsync(IAliveEntity target, Func<BuffInstance, CardDto, bool> removes)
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
                await LiftAsync(target, removed);
            }
        }
    }

    public async Task ClearAsync(IAliveEntity target)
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
                await SendIconRemovalAsync(target, removed, announce: false);
            }
        }
    }

    public async Task LiftAsync(IAliveEntity target, short cardId)
    {
        if (target.BuffState() is { } buffs && buffs.TryRemove(cardId, out var removed))
        {
            await LiftAsync(target, removed);
        }
    }

    private async Task LiftAsync(IAliveEntity target, BuffInstance removed)
    {
        if (!removed.IsPermanent)
        {
            await target.AnnounceBuffAsync(removed, Game18NConstString.BuffLifted,
                removed.BuffType == BuffType.Bad ? SayColorType.Yellow : SayColorType.WhiteTimeout);
        }

        await SendIconRemovalAsync(target, removed, announce: false);
    }

    // The client keeps a greyed icon on bf_e; a bf with no duration left is what takes it down.
    // Cards cleared by a death or a change of specialist go without a line.
    private async Task SendIconRemovalAsync(IAliveEntity target, BuffInstance buff, bool announce = true)
    {
        if (target.MapInstance != null && target.GenerateShadow(buff, false) is { } shadow)
        {
            await target.MapInstance.SendPacketAsync(shadow);
        }

        if (announce && !buff.IsPermanent)
        {
            await target.AnnounceBuffAsync(buff, Game18NConstString.LostSideEffect);
        }

        await BuffChanges.RaiseAsync(gameEvents, target, buff);
        if (TotemEnd(target, buff.CardId) == null)
        {
            await target.TakeDownBuffIconAsync(buff);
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

    public Task ApplyOnceAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards) => Vitals.ApplyOnceAsync(target, bCards);

    public Task ApplyCastingEffectsAsync(IAliveEntity caster, int mpSpent = 0, bool attackSkill = false) =>
        Vitals.ApplyCastingEffectsAsync(caster, mpSpent, attackSkill);

    public Task ApplyKillerHpCardsAsync(IAliveEntity victim, IAliveEntity killer) => Vitals.ApplyKillerHpCardsAsync(victim, killer);

    public async Task<IReadOnlyList<BuffInstance>> TickAsync(IAliveEntity target)
    {
        var buffs = target.BuffState();
        if (buffs == null || buffs.IsEmpty)
        {
            return EmptyExpired;
        }

        var now = clock.GetCurrentInstant();
        // What a card still owed when it ran out between two ticks lands before the card goes.
        foreach (var end in buffs.Values.Where(b => b.ExpiresAt <= now).Select(b => b.ExpiresAt).Distinct().Order().ToList())
        {
            await PulseAsync(target, buffs, end - Duration.Epsilon);
        }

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
            await Vitals.TakeStoredDamageAsync(target, buff);
            if (target is PlayerComponentBundle player)
            {
                await gameEvents.RaiseAsync(new BuffExpiredEvent(player, buff.CardId));
            }
        }

        await PulseAsync(target, buffs, now);

        return expired;
    }

    private async Task PulseAsync(IAliveEntity target, ConcurrentDictionary<short, BuffInstance> buffs, Instant now)
    {
        await Pulse.PulseAsync(target, buffs, now);
        await Pulse.PulseAurasAsync(target, buffs, now);
    }

    public Task InflictCardsAsync(IAliveEntity target, IAliveEntity? caster,
        IReadOnlyList<BCardDto> skillBCards) => Reactions.InflictAsync(target, caster, skillBCards, onCaster: false);

    public Task InflictCasterCardsAsync(IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards) =>
        Reactions.InflictAsync(caster, caster, skillBCards, onCaster: true);

    public Task ChangeBarsBySkillAsync(IAliveEntity target, IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards, bool onCaster) =>
        Reactions.ChangeBarsBySkillAsync(target, caster, skillBCards, onCaster);

    private const int DamagePerUnit = 1000;

    public async Task CountDamageTakenAsync(IAliveEntity target, int damage)
    {
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return;
        }

        // The card that follows an ended one is not hurt by the same blow.
        foreach (var (cardId, buff) in buffs.ToArray())
        {
            if (buff.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.SeSpecialistEndsOnDamageTaken) is not { } limit)
            {
                continue;
            }

            var counted = buff with { DamageTaken = buff.DamageTaken + damage };
            if (!buffs.TryUpdate(cardId, counted, buff) || counted.DamageTaken < limit.SecondData * DamagePerUnit)
            {
                continue;
            }

            await RemoveAsync(target, cardId);
            await ApplyTimeoutBuffAsync(target, counted);
        }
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
            if (!buff.BCards.Any(b => b.Effect() is BCardEffect.BuffEndsAfterHitCount or BCardEffect.BuffEndsAfterDamageTaken
                    or BCardEffect.StoredDamageTakenAppliedOnExpiry))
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

    public async Task ProlongAsync(IAliveEntity target, BCardEffect effect)
    {
        if (target.BuffState() is not { } buffs)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        foreach (var (cardId, buff) in buffs)
        {
            if (buff.ExpiresAt <= now || buff.ExpiresAt == Instant.MaxValue
                || buff.BCards.FirstOrDefault(b => b.Effect() == effect) is not { } line
                || buff.TimesProlonged >= line.SecondData || !randomProvider.RollsPercent(line.FirstData))
            {
                continue;
            }

            var prolonged = buff with { ExpiresAt = buff.ExpiresAt + Prolongation, TimesProlonged = buff.TimesProlonged + 1 };
            if (buffs.TryUpdate(cardId, prolonged, buff) && target.MapInstance is { } map)
            {
                await map.SendPacketAsync(new BfPacket
                {
                    VisualType = target.VisualType,
                    VisualId = target.VisualId,
                    Buff = new BfPacket.BuffElementSubPacket
                    {
                        ChargeValue = 0,
                        BuffId = cardId,
                        Duration = (int)((prolonged.ExpiresAt - now).TotalMilliseconds / 100),
                    },
                    BuffLevel = buff.CasterLevel ?? 0,
                });
            }
        }
    }

    public async Task CountAttackMadeAsync(IAliveEntity attacker, bool landed = true)
    {
        var buffs = attacker.BuffState();
        if (buffs == null)
        {
            return;
        }

        foreach (var (cardId, buff) in buffs)
        {
            var limits = !landed ? [] : buff.BCards.Where(b => b.Effect() == BCardEffect.SpecialDamageAndExplosionsEffectEndsAfterAttacks).ToList();
            if (limits.Count == 0 && buff.BCards.All(b => b.Effect() != BCardEffect.AttackPerStack))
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

    private async Task ApplyTimeoutBuffAsync(IAliveEntity target, BuffInstance expired)
    {
        var card = cardCatalog.GetCard(expired.CardId);
        if (card == null || card.TimeoutBuff == 0 || !randomProvider.RollsPercent(card.TimeoutBuffChance))
        {
            return;
        }

        var followUp = cardCatalog.GetCard(card.TimeoutBuff);
        if (followUp == null || await Reactions.ResistsAsync(target, followUp))
        {
            return;
        }

        // The caster may have died or left since, and reads back as nobody then.
        await ApplyAsync(target, followUp, cardCatalog.GetCardBCards(followUp.CardId), expired.Caster, expired.CasterLevel);
    }

    // Each BCard with a chance is rolled once when its card lands and stays out of this application if it misses.
    private IReadOnlyList<BCardDto> RollChances(IReadOnlyList<BCardDto> bCards)
    {
        if (!bCards.Any(b => b.Chance is > 0 and < 100))
        {
            return bCards;
        }

        return bCards.Where(b => b.Chance is 0 or >= 100 || randomProvider.RollsPercent(b.Chance)).ToArray();
    }

    private static BuffType ClassifyBuffType(CardDto card) => card.BuffType;

    private bool HoldsAStrongerCard(ConcurrentDictionary<short, BuffInstance> buffs, CardDto card)
    {
        if (card.GroupId == 0 || card.BuffType == BuffType.Neutral)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        return buffs.Values.Any(buff => buff.ExpiresAt > now
            && cardCatalog.GetCard(buff.CardId) is { } held && held.GroupId == card.GroupId && held.Level > card.Level);
    }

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
                await LiftAsync(target, removed);
            }
        }
    }
}
