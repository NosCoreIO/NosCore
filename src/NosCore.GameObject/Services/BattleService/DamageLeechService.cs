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
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class DamageLeechService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    INpcCombatCatalog npcCombatCatalog, IRandomProvider random, IGameEventDispatcher gameEvents)
    : IDamageLeechService
{
    // The card texts cap 20/11 and 20/21 at "10% of the max. HP/MP of the player with the buff per attack",
    // and 20/12 at 50% of the max. HP.
    private const int MaxGainPercentOfMax = 10;
    private const int MaxLossPercentOfMaxHp = 50;

    public async Task ApplyAsync(IAliveEntity attacker, int damageDealt)
    {
        if (damageDealt <= 0 || !attacker.IsAlive)
        {
            return;
        }

        var cards = HeldCards(attacker);
        var gain = Math.Min((long)damageDealt * Sum(cards, BCardEffect.ReflectionHpIncreased, attacker.Level) / 100,
                (long)attacker.MaxHp * MaxGainPercentOfMax / 100)
            + CappedShare(cards, BCardEffect.QuestRestoreHpFromDamage, damageDealt)
            + MissingHpShare(cards, attacker, damageDealt);
        var loss = Math.Min((long)damageDealt * Sum(cards, BCardEffect.ReflectionHpDecreased, attacker.Level) / 100,
            (long)attacker.MaxHp * MaxLossPercentOfMaxHp / 100);
        var mpGain = CappedShare(cards, BCardEffect.QuestRestoreMpFromDamage, damageDealt)
            + Math.Min((long)damageDealt * Sum(cards, BCardEffect.ReflectionMpIncreased, attacker.Level) / 100,
                (long)attacker.MaxMp * MaxGainPercentOfMax / 100)
            - (long)damageDealt * Sum(cards, BCardEffect.ReflectionMpDecreased, attacker.Level) / 100;
        await RecoverAsync(attacker, gain - loss, mpGain);
    }

    public async Task ReceiveAsync(IAliveEntity target, int damageTaken)
    {
        if (damageTaken <= 0 || !target.IsAlive)
        {
            return;
        }

        var cards = HeldCards(target);
        var (hpPercent, mpPercent) = CountHitRecovery(target, buffService.GetActiveBuffs(target).Select(b => b.CardId).ToHashSet());
        await RecoverAsync(target,
            CappedShare(cards, BCardEffect.LordHatusRestoreHpFromDamageTaken, damageTaken) + (long)target.MaxHp * hpPercent / 100,
            CappedShare(cards, BCardEffect.LordHatusRestoreMpFromDamageTaken, damageTaken) + (long)target.MaxMp * mpPercent / 100);
    }

    // FirstData is the share of the maximum restored per hit taken, SecondData how many hits a buff rewards.
    private static (long Hp, long Mp) CountHitRecovery(IAliveEntity target, IReadOnlySet<short> active)
    {
        long hp = 0, mp = 0;
        var buffs = target.BuffState();
        if (buffs == null)
        {
            return (0, 0);
        }

        foreach (var (cardId, buff) in buffs)
        {
            var cards = buff.BCards.Where(c => c.Effect() is BCardEffect.DamageHpPerAttackReceived
                or BCardEffect.DamageMpPerAttackReceived).ToList();
            if (cards.Count == 0 || !active.Contains(cardId) || buff.HitsRecovered >= cards.Max(c => c.SecondData)
                || !buffs.TryUpdate(cardId, buff with { HitsRecovered = buff.HitsRecovered + 1 }, buff))
            {
                continue;
            }

            foreach (var card in cards.Where(c => buff.HitsRecovered < c.SecondData))
            {
                if (card.Effect() == BCardEffect.DamageHpPerAttackReceived)
                {
                    hp += card.FirstData;
                }
                else
                {
                    mp += card.FirstData;
                }
            }
        }

        return (hp, mp);
    }

    public async Task DodgedAsync(IAliveEntity target)
    {
        var missing = target.MaxHp - target.Hp;
        if (missing <= 0 || !target.IsAlive)
        {
            return;
        }

        var gain = HeldCards(target).Sum(card => card.Effect() switch
        {
            BCardEffect.RecoveryHpOnDodge => card.FirstData,
            BCardEffect.HpFromMissingHpOnDodge => (long)missing * card.FirstData / 100,
            _ => 0L,
        });
        await RecoverAsync(target, Math.Clamp(gain, 0, missing), 0);
    }

    private List<BCardDto> HeldCards(IAliveEntity entity) =>
        buffService.GetActiveBuffs(entity).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(entity).BCards ?? [])
            .ToList();

    private static async Task RecoverAsync(IAliveEntity entity, long hpChange, long mpChange)
    {
        var hp = hpChange == 0 ? entity.Hp : (int)Math.Clamp(entity.Hp + hpChange, 1, entity.MaxHp);
        var mp = mpChange == 0 ? entity.Mp : (int)Math.Clamp(entity.Mp + mpChange, 0, entity.MaxMp);
        if (hp == entity.Hp && mp == entity.Mp)
        {
            return;
        }

        entity.Hp = hp;
        entity.Mp = mp;
        if (entity is PlayerComponentBundle player)
        {
            await player.SendPacketAsync(player.GenerateStat());
        }
    }

    // The share of the damage grows with the missing HP: a quarter of the HP gone at FirstData 5 gives back 5%.
    private static long MissingHpShare(List<BCardDto> cards, IAliveEntity attacker, int damage)
    {
        if (attacker.MaxHp <= 0)
        {
            return 0;
        }

        var missingPercent = (long)(attacker.MaxHp - attacker.Hp) * 100 / attacker.MaxHp;
        return cards.Where(c => c.Effect() == BCardEffect.SummonedMonsterAttackHpFromDamageByMissingHp && c.FirstData > 0)
            .Sum(c => damage * missingPercent / c.FirstData / 100);
    }

    // FirstData is the share of the damage in percent, SecondData the most one hit can give back.
    private static long CappedShare(List<BCardDto> cards, BCardEffect effect, int damage) =>
        cards.Where(c => c.Effect() == effect)
            .Sum(c => Math.Min((long)damage * c.FirstData / 100, c.SecondData > 0 ? c.SecondData : long.MaxValue));

    public async Task DrainAsync(IAliveEntity attacker, IAliveEntity target, IReadOnlyList<BCardDto> skillCards)
    {
        if (!attacker.IsAlive || !target.IsAlive)
        {
            return;
        }

        var hpBefore = (attacker.Hp, attacker.Mp, target.Hp, target.Mp);
        foreach (var card in DrainSources(attacker, skillCards))
        {
            switch (card.Effect())
            {
                case BCardEffect.DrainAndStealLeechEnemyHp when random.RollsPercent(card.FirstData):
                    var hp = Math.Min(card.SecondData, target.Hp - 1);
                    target.Hp -= Math.Max(0, hp);
                    attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + Math.Max(0, hp));
                    break;
                case BCardEffect.DrainAndStealLeechEnemyMp when random.RollsPercent(card.FirstData):
                    var mp = Math.Min(card.SecondData, target.Mp);
                    target.Mp -= Math.Max(0, mp);
                    attacker.Mp = Math.Min(attacker.MaxMp, attacker.Mp + Math.Max(0, mp));
                    break;
                case BCardEffect.DrainAndStealConvertEnemyHptoMp:
                    var converted = Math.Min(BattleStatsProvider.ScaleByLevel(card, attacker.Level), target.Hp - 1);
                    target.Hp -= Math.Max(0, converted);
                    attacker.Mp = Math.Min(attacker.MaxMp, attacker.Mp + Math.Max(0, converted));
                    break;
                case BCardEffect.ReflectionRemainingMpLostChance when random.RollsPercent(card.FirstData):
                    target.Mp -= target.Mp * Math.Clamp(card.SecondData, 0, 100) / 100;
                    break;
            }
        }

        if (hpBefore == (attacker.Hp, attacker.Mp, target.Hp, target.Mp))
        {
            return;
        }

        foreach (var entity in new[] { attacker, target })
        {
            if (entity is PlayerComponentBundle player)
            {
                await player.SendPacketAsync(player.GenerateStat());
            }
        }

        if (hpBefore.Item4 > 0 && target.Mp == 0)
        {
            await gameEvents.RaiseAsync(new MpDepletedEvent(target));
        }
    }

    private IEnumerable<BCardDto> DrainSources(IAliveEntity attacker, IReadOnlyList<BCardDto> skillCards)
    {
        var passives = attacker is INonPlayableEntity { NpcMonster: { } monster } and not MateComponentBundle
            ? npcCombatCatalog.GetNpcBCards(monster.NpcMonsterVNum).Where(c => c.Slot == 0)
            : [];
        // A buff's card with an interval drains on the pulse instead (BuffService).
        return skillCards
            .Concat(buffService.GetActiveBuffs(attacker).SelectMany(b => b.BCards).Where(c => c.ThirdData <= 0))
            .Concat(equipmentStatsService.Resolve(attacker).BCards ?? [])
            .Concat(passives);
    }

    private static int Sum(List<BCardDto> cards, BCardEffect effect, int level) =>
        cards.Where(c => c.Effect() == effect).Sum(c => BattleStatsProvider.ScaleByLevel(c, level));
}
