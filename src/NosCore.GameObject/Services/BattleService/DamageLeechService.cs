//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

public sealed class DamageLeechService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    ILastingEffectService lastingEffects, IHeldEffectService heldEffects, IRandomProvider random, IGameEventDispatcher gameEvents)
    : IDamageLeechService
{
    // The card texts cap 20/11 and 20/21 at "10% of the max. HP/MP of the player with the buff per attack",
    // and 20/12 at 50% of the max. HP.
    private const int MaxGainPercentOfMax = 10;
    private const int MaxLossPercentOfMaxHp = 50;
    private const int LeechEffect = 18;

    public async Task ApplyAsync(IAliveEntity attacker, int damageDealt)
    {
        if (damageDealt <= 0 || !attacker.IsAlive)
        {
            return;
        }

        var totals = new HitRecoveryTotals(attacker, damageDealt, random);
        foreach (var card in heldEffects.Of(attacker))
        {
            BCardEffectDispatch.ApplyDamageDealt(new BCardLineContext<HitRecoveryTotals>(totals, card, attacker.Level));
        }

        var gain = Math.Min((long)damageDealt * totals.HpPercent / 100, (long)attacker.MaxHp * MaxGainPercentOfMax / 100)
            + totals.Hp;
        var loss = Math.Min((long)damageDealt * totals.HpLossPercent / 100, (long)attacker.MaxHp * MaxLossPercentOfMaxHp / 100);
        var mpGain = totals.Mp
            + Math.Min((long)damageDealt * totals.MpPercent / 100, (long)attacker.MaxMp * MaxGainPercentOfMax / 100);
        await RecoverAsync(attacker, gain, mpGain, loss, (long)damageDealt * totals.MpLossPercent / 100);
    }

    public async Task ReceiveAsync(IAliveEntity target, int damageTaken)
    {
        if (damageTaken <= 0 || !target.IsAlive)
        {
            return;
        }

        var totals = new HitRecoveryTotals(target, damageTaken, random);
        foreach (var card in heldEffects.Of(target))
        {
            BCardEffectDispatch.ApplyDamageTaken(new BCardLineContext<HitRecoveryTotals>(totals, card, target.Level));
        }

        var (hpPercent, mpPercent, gaugePoints) = CountHitRecovery(target, buffService.GetActiveBuffs(target).Select(b => b.CardId).ToHashSet());
        await RecoverAsync(target,
            totals.Hp + (long)target.MaxHp * (hpPercent + SetRecoveryPercent(target, damageTaken)) / 100,
            totals.Mp + (long)target.MaxMp * mpPercent / 100);
        if (gaugePoints > 0 && target is PlayerComponentBundle specialist)
        {
            await gameEvents.RaiseAsync(new SpecialistGaugeFilledEvent(specialist, gaugePoints));
        }
    }

    private int SetRecoveryPercent(IAliveEntity target, int damageTaken) =>
        (equipmentStatsService.Resolve(target).Sets ?? [])
            .Where(set => set.RecoveryChance > 0
                && damageTaken * 100L >= (long)target.MaxHp * set.RecoveryMinDamagePercent
                && random.Next(0, 100) < set.RecoveryChance)
            .Sum(set => set.RecoveryPercent);

    // FirstData is the share of the maximum restored, or the gauge points added, per hit taken; SecondData how many hits a buff rewards.
    private static (long Hp, long Mp, int GaugePoints) CountHitRecovery(IAliveEntity target, IReadOnlySet<short> active)
    {
        long hp = 0, mp = 0;
        var gaugePoints = 0;
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return (0, 0, 0);
        }

        foreach (var (cardId, buff) in buffs)
        {
            var cards = buff.BCards.Where(c => c.Effect() is BCardEffect.DamageHpPerAttackReceived
                or BCardEffect.DamageMpPerAttackReceived or BCardEffect.GaugeIncreasedOnDamageTaken).ToList();
            if (cards.Count == 0 || !active.Contains(cardId) || buff.HitsRecovered >= cards.Max(c => c.SecondData)
                || !buffs.TryUpdate(cardId, buff with { HitsRecovered = buff.HitsRecovered + 1 }, buff))
            {
                continue;
            }

            foreach (var card in cards.Where(c => buff.HitsRecovered < c.SecondData))
            {
                switch (card.Effect())
                {
                    case BCardEffect.DamageHpPerAttackReceived:
                        hp += card.FirstData;
                        break;
                    case BCardEffect.DamageMpPerAttackReceived:
                        mp += card.FirstData;
                        break;
                    default:
                        gaugePoints += card.FirstData;
                        break;
                }
            }
        }

        return (hp, mp, gaugePoints);
    }

    public async Task DodgedAsync(IAliveEntity target)
    {
        var missing = target.MaxHp - target.Hp;
        if (missing <= 0 || !target.IsAlive)
        {
            return;
        }

        var totals = new HitRecoveryTotals(target, 0, random);
        foreach (var card in heldEffects.Of(target))
        {
            BCardEffectDispatch.ApplyDodge(new BCardLineContext<HitRecoveryTotals>(totals, card, target.Level));
        }

        await RecoverAsync(target, Math.Clamp(totals.Hp, 0, missing), 0);
    }

    private async Task RecoverAsync(IAliveEntity entity, long hpGain, long mpGain, long hpLoss = 0, long mpLoss = 0)
    {
        var hpChange = (buffService.BlocksHpRecovery(entity) ? 0 : hpGain) - hpLoss;
        var mpChange = (buffService.BlocksMpRecovery(entity) ? 0 : mpGain) - mpLoss;
        var hp = hpChange == 0 ? entity.Hp : (int)Math.Clamp(entity.Hp + hpChange, 1, entity.MaxHp);
        var mp = mpChange == 0 ? entity.Mp : (int)Math.Clamp(entity.Mp + mpChange, 0, entity.MaxMp);
        if (hp == entity.Hp && mp == entity.Mp)
        {
            return;
        }

        entity.Hp = hp;
        entity.Mp = mp;
        await entity.ShowOwnBarsAsync();
    }

    public async Task DrainAsync(IAliveEntity attacker, IAliveEntity target, IReadOnlyList<BCardDto> skillCards)
    {
        if (!attacker.IsAlive || !target.IsAlive)
        {
            return;
        }

        var hpBefore = (attacker.Hp, attacker.Mp, target.Hp, target.Mp);
        var totals = new DrainTotals(attacker, target, random, buffService.KeepsMp(target));
        foreach (var card in DrainSources(attacker, skillCards))
        {
            BCardEffectDispatch.ApplyDrain(new BCardLineContext<DrainTotals>(totals, card, attacker.Level));
        }

        if (buffService.BlocksHpRecovery(attacker))
        {
            attacker.Hp = Math.Min(attacker.Hp, hpBefore.Item1);
        }

        if (buffService.BlocksMpRecovery(attacker))
        {
            attacker.Mp = Math.Min(attacker.Mp, hpBefore.Item2);
        }

        target.Mp -= Math.Min(totals.MpToTake, MpTakenByHit(attacker));
        if (hpBefore == (attacker.Hp, attacker.Mp, target.Hp, target.Mp))
        {
            return;
        }

        await attacker.ShowOwnBarsAsync();
        await target.ShowOwnBarsAsync();
        if (target.Hp < hpBefore.Item3)
        {
            await ShowLeechAsync(attacker, target, hpBefore.Item3 - target.Hp);
        }

        if (hpBefore.Item4 > 0 && target.Mp == 0)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }
    }

    // The leeched HP floats beside the damage of the blow; the thief only glows over a player.
    private static async Task ShowLeechAsync(IAliveEntity attacker, IAliveEntity target, int leechedHp)
    {
        await target.ShowHpChangeAsync(-leechedHp);
        if (target is PlayerComponentBundle)
        {
            await target.MapInstance.SendPacketAsync(attacker.GenerateEff(LeechEffect));
        }
    }

    // On a card this effect empties its bearer's own bar; a monster aims it at whoever it hits.
    private int MpTakenByHit(IAliveEntity attacker) => lastingEffects.Of(attacker).Lines
        .Where(c => c.Recipient == BCardRecipient.Enemy && c.Effect() == BCardEffect.HealingBurningAndCastingDecreaseMp)
        .Sum(c => BattleStatsProvider.ScaleByLevel(c, attacker.Level));

    // A buff's card with an interval drains on the pulse instead (BuffService).
    private IEnumerable<BCardDto> DrainSources(IAliveEntity attacker, IReadOnlyList<BCardDto> skillCards) => skillCards
        .Concat(buffService.GetActiveBuffs(attacker).SelectMany(b => b.BCards).Where(c => c.ThirdData <= 0))
        .Concat(lastingEffects.Of(attacker).Lines);
}
