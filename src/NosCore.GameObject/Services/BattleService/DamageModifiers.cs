//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// The fixed additions and percentages a hit picks up from its skill, its target and the attacker's
// cards, with no roll involved.
public static class DamageModifiers
{
    // Damage received in PvP is reduced by at most 75%.
    private const int MaxPvpDefencePercent = 75;

    public static int PvpDamage(int damage, CombatStats attacker, CombatStats defender) =>
        (int)((long)damage / 2
            * Math.Max(0, 100 + attacker.PvpAttackPercent + FactionDamagePercent(attacker, defender)) / 100
            * (100 - Math.Min(MaxPvpDefencePercent, defender.PvpDefencePercent)) / 100);

    private static int FactionDamagePercent(CombatStats attacker, CombatStats defender) => defender.Faction switch
    {
        FactionType.Angel => attacker.AngelDamagePercent,
        FactionType.Demon => attacker.DemonDamagePercent,
        _ => 0,
    };

    // Types 61/5 and 62/5 on a skill: flat damage per card of one kind the target bears, capped,
    // counting only cards above the level the skill names when it names one.
    public static long BuffStackDamage(SkillInfo skill, CombatStats defender)
    {
        long damage = 0;
        foreach (var card in skill.BCards)
        {
            var kind = card.Effect() switch
            {
                BCardEffect.DamagePerBuffStack => BuffType.Good,
                BCardEffect.DamagePerDebuffStack => BuffType.Bad,
                _ => (BuffType?)null,
            };
            if (kind is not { } counted)
            {
                continue;
            }

            var floorEffect = counted == BuffType.Good
                ? BCardEffect.HideBarrelSkillOnlyEnemiesWithBuffsAbove
                : BCardEffect.HideBarrelSkillOnlyEnemiesWithDebuffsAbove;
            var floor = skill.BCards.FirstOrDefault(b => b.Effect() == floorEffect)?.FirstData ?? -1;
            var stacks = defender.Buffs?.Count(b => b.BuffType == counted && b.Level > floor) ?? 0;
            damage += Math.Min((long)card.FirstData * stacks, card.SecondData);
        }

        return damage;
    }

    public static int ApplyDealtPercent(CombatStats attacker, CombatStats defender, int damage)
    {
        var percent = attacker.DamageDealtPercent + (defender.IsMapBoss ? attacker.MapBossDamagePercent : 0)
            + (defender.IsMonster ? attacker.MonsterDamagePercent : 0)
            + (defender.IsSealedVesselMonster ? attacker.SealedVesselDamagePercent : 0)
            - (attacker.IsMonster ? defender.MonsterDamageTakenReducedPercent : 0);
        foreach (var bonus in attacker.LowHpTargetDamage ?? [])
        {
            if (defender.HpPercent < bonus.HpPercent)
            {
                percent += bonus.Percent;
            }
        }

        if (attacker.RaceDamage != null && defender.Race is { } race)
        {
            foreach (var bonus in attacker.RaceDamage)
            {
                if (bonus.Matches(race, defender.RaceType))
                {
                    percent += bonus.Percent;
                }
            }
        }

        return (int)Math.Clamp((long)damage * (100 + percent) / 100, int.MinValue, int.MaxValue);
    }

    // Gear and buffs reach the stats; a learned upgrade skill's card rides on the skill it upgrades.
    public static int RaceAttackBonus(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        if (defender.Race is not { } race)
        {
            return 0;
        }

        var bonus = 0;
        foreach (var card in attacker.RaceAttack ?? [])
        {
            if (card.Matches(race, defender.RaceType))
            {
                bonus += card.Value;
            }
        }

        foreach (var bCard in skill.BCards.Concat(skill.ChargeBCards ?? []))
        {
            if (RaceAttack.FromBCard(bCard) is { } card && card.Matches(race, defender.RaceType))
            {
                bonus += card.Value;
            }
        }

        return bonus;
    }

    public static int RaceCriticalBonus(CombatStats defender, SkillInfo skill)
    {
        if (defender.Race is not { } race)
        {
            return 0;
        }

        var bonus = 0;
        foreach (var bCard in skill.BCards.Concat(skill.ChargeBCards ?? []))
        {
            if (RaceAttack.CriticalFromBCard(bCard) is { } card && card.Matches(race, defender.RaceType))
            {
                bonus += card.Value;
            }
        }

        return bonus;
    }

    public static int SkillAttackBonus(SkillInfo skill, AttackKind kind, int level) =>
        AttackBonus(skill.BCards, kind, level) + AttackBonus(skill.ChargeBCards ?? [], kind, level);

    // A pinpoint attack hits a target with pierced armour harder.
    public static int PinpointPercent(SkillInfo skill, CombatStats defender) =>
        defender.Buffs is { } buffs && buffs.Any(buff => buff.BCards.Any(b =>
            b.Effect() is BCardEffect.ArmourPiercingPierceArmour or BCardEffect.ArmourPiercingPierceArmourThoroughly))
            ? skill.BCards.Where(b => b.Effect() == BCardEffect.ArmourPiercingCountsAsPinpoint).Sum(b => b.FirstData)
            : 0;

    private static int AttackBonus(IReadOnlyList<BCardDto> cards, AttackKind kind, int level)
    {
        var bonus = 0;
        foreach (var card in cards)
        {
            var value = BattleStatsProvider.ScaleByLevel(card, level);
            bonus += (card.Effect(), kind) switch
            {
                (BCardEffect.AttackPowerAllAttacksIncreased, _) => value,
                (BCardEffect.AttackPowerAllAttacksDecreased, _) => -value,
                (BCardEffect.AttackPowerMeleeAttacksIncreased, AttackKind.Melee) => value,
                (BCardEffect.AttackPowerMeleeAttacksDecreased, AttackKind.Melee) => -value,
                (BCardEffect.AttackPowerRangedAttacksIncreased, AttackKind.Ranged) => value,
                (BCardEffect.AttackPowerRangedAttacksDecreased, AttackKind.Ranged) => -value,
                (BCardEffect.AttackPowerMagicalAttacksIncreased, AttackKind.Magical) => value,
                (BCardEffect.AttackPowerMagicalAttacksDecreased, AttackKind.Magical) => -value,
                _ => 0,
            };
        }

        return bonus;
    }

    // A ranged hit on a target in the same or a neighbouring cell keeps 70% of what gets past the
    // defence, rounded up, unless the skill or the attacker's cards waive it (16/31).
    public static int CloseRangePenalty(CombatStats attacker, SkillInfo skill, AttackKind kind, int damage) =>
        kind == AttackKind.Ranged && attacker.TargetDistance <= 1 && !attacker.NoCloseRangePenalty
            && !skill.BCards.Any(b => b.Effect() == BCardEffect.GuarantedDodgeRangedAttackNoPenalty)
            ? (int)Math.Ceiling(damage * 0.7)
            : damage;

    public static int ByDistance(CombatStats attacker, int damage) =>
        attacker.DamagePerCellPercent == 0 || attacker.TargetDistance == int.MaxValue || damage <= 0
            ? damage
            : (int)((long)damage * Math.Max(0, 100 + attacker.DamagePerCellPercent * attacker.TargetDistance) / 100);
}
