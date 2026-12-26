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
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// What the cards a bearer holds do on each interval they are due: HP and MP over time, drains,
// side effects that start late, cards that spread, and areas around the bearer.
public sealed class BuffPulse(IBuffService buffService, ICardCatalog cardCatalog, IRandomProvider randomProvider,
    IGameEventDispatcher gameEvents, ITargetResolver targetResolver, BuffReactions reactions, BuffVitals vitals)
{
    // Summons draw on their summoner's bar. The Holy Totem leaves on its own timer.
    private async Task FillGaugeAsync(IAliveEntity bearer, int points, int secondPoints)
    {
        var summon = bearer as MonsterComponentBundle?;
        if ((summon?.Summoner() ?? bearer) is not PlayerComponentBundle specialist)
        {
            return;
        }

        await gameEvents.RaiseAsync(new SpecialistGaugeFilledEvent(specialist, points, secondPoints));
        if (points < 0 && specialist.GaugePoints == 0 && summon is { IsAlive: true, VNum: not MonsterBundleExtensions.HolyTotem } fuelled)
        {
            await fuelled.DieByOwnHandAsync(buffService, gameEvents);
        }
    }

    // Area damage follows the rule of periodic damage: it never takes the last hit point.
    public async Task PulseAurasAsync(IAliveEntity bearer, ConcurrentDictionary<short, BuffInstance> buffs, Instant now)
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
                    var damage = BattleStatsProvider.ScaleSecondByLevel(bCard, bearer.Level);
                    foreach (var target in targetResolver.ResolveAround(bearer, map, bCard.FirstData))
                    {
                        var hp = Math.Max(Math.Min(1, target.Hp), target.Hp - damage);
                        if (hp != target.Hp)
                        {
                            var hpChange = hp - target.Hp;
                            target.Hp = hp;
                            await target.ShowVitalsAsync(hpChange);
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
                        if (!await reactions.ResistsAsync(target, card))
                        {
                            await buffService.ApplyAsync(target, card, cardCatalog.GetCardBCards(card.CardId), bearer);
                        }
                    }
                }
            }
        }
    }

    // Periodic damage never takes the last hit point, so it never kills and never awards a kill.
    // A drain takes from the bearer and gives what it took to whoever applied the card.
    public async Task PulseAsync(IAliveEntity target, ConcurrentDictionary<short, BuffInstance> buffs, Instant now)
    {
        var tally = new PulseVitals();
        var oneOff = false;
        List<(IAliveEntity? Caster, long Hp, long Mp)>? drains = null;
        List<BuffInstance>? startedSideEffects = null;
        var debuffs = buffs.Values.Count(b => b.BuffType == BuffType.Bad && b.ExpiresAt > now);
        var pulse = new PulseTotals(target, buffs.Values.Count(b => b.BuffType == BuffType.Good && b.ExpiresAt > now), debuffs, randomProvider);
        List<(BCardDto BCard, long Times)>? spreads = null;
        List<(BuffInstance Buff, BCardDto BCard, long Times)>? cardChances = null;
        foreach (var (cardId, buff) in buffs)
        {
            if (buff.ExpiresAt <= now || buff.PulsedUntil >= now)
            {
                continue;
            }

            pulse.DrainedHp = pulse.DrainedMp = 0;
            var activated = buff.SideEffectsDue(now) ? buff.PendingSideEffects : [];
            foreach (var bCard in buff.BCards)
            {
                Accumulate(bCard, buff.PulsesDue(bCard, now));
            }

            oneOff = true;
            foreach (var bCard in activated)
            {
                Accumulate(bCard, bCard.ThirdData <= 0 ? 1 : 0);
            }

            oneOff = false;

            if (pulse.DrainedHp > 0 || pulse.DrainedMp > 0)
            {
                (drains ??= []).Add((buff.Caster, pulse.DrainedHp, pulse.DrainedMp));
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

                var effect = bCard.Effect();
                if (BCardVitals.TryGet(effect, out var vital))
                {
                    tally.Add(vital, bCard, times, target, oneOff);
                    return;
                }

                if (BuffReactions.IsSpread(effect))
                {
                    (spreads ??= []).Add((bCard, times));
                }
                else if (BuffReactions.IsCardChance(effect))
                {
                    (cardChances ??= []).Add((buff, bCard, times));
                }
                else
                {
                    BCardEffectDispatch.ApplyPulse(new BCardPulseContext(pulse, bCard, buff, times));
                }
            }
        }

        foreach (var (bCard, times) in spreads ?? [])
        {
            await reactions.SpreadAsync(target, bCard, times);
        }

        foreach (var (source, bCard, times) in cardChances ?? [])
        {
            await reactions.CauseOrRemoveCardAsync(target, source, bCard, times);
        }

        foreach (var started in startedSideEffects ?? [])
        {
            await BuffChanges.RaiseAsync(gameEvents, target, started);
            await target.AnnounceBuffAsync(started, Game18NConstString.SideEffectStarted);
            if (target.MapInstance != null && target.GenerateShadow(started, true) is { } shadow)
            {
                await target.MapInstance.SendPacketAsync(shadow);
            }
        }

        if (pulse.GaugePoints != 0 || pulse.SecondGaugePoints != 0)
        {
            await FillGaugeAsync(target, (int)pulse.GaugePoints, (int)pulse.SecondGaugePoints);
        }

        if (pulse.SpeedChanged)
        {
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(target));
        }

        if (pulse.DrawsAttention)
        {
            await gameEvents.RaiseAsync(new AttentionDrawnEvent(target));
        }

        tally.Add(pulse);
        var mpLosses = pulse.MpLosses;
        if ((tally.IsEmpty && drains == null && mpLosses == null) || !target.IsAlive)
        {
            return;
        }

        var noHpLoss = buffService.KeepsHp(target);
        var noMpLoss = buffService.KeepsMp(target);
        var hpGain = buffService.BlocksHpRecovery(target) ? 0 : tally.HpGain(target);
        // 61/21 and 61/22: the bearer's damage over time grows or shrinks with each debuff it bears.
        var debuffDamagePercent = buffs.Values.Where(b => b.ExpiresAt > now).SelectMany(b => b.BCards).Sum(b => b.Effect() switch
        {
            BCardEffect.DebuffDamagePerStackIncreased => Math.Min((long)b.FirstData * debuffs, b.SecondData),
            BCardEffect.DebuffDamagePerStackReduced => -Math.Min((long)b.FirstData * debuffs, b.SecondData),
            _ => 0,
        });
        var hpLoss = noHpLoss ? 0 : tally.HpLoss(target, debuffDamagePercent);
        var mpGain = buffService.BlocksMpRecovery(target) ? 0 : tally.MpGain(target);
        var mpLoss = noMpLoss ? 0 : tally.MpLoss(target);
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
            if (caster != null && target.MapInstance is { } map && BuffVitals.IsOn(caster, map))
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
            await target.ShowVitalsAsync(hpChange);
        }

        if (mpRanOut)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }

        foreach (var (caster, gainedHp, gainedMp) in gains ?? [])
        {
            await vitals.GiveAsync(caster, gainedHp, gainedMp);
        }
    }
}
