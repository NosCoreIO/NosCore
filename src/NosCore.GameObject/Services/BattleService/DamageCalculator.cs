//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Player and monster damage. The calculator is stateless apart from RNG — all inputs come from the resolved CombatStats
// of both sides plus the SkillInfo. Keeping this symmetrical lets the same function
// service character→monster, monster→character and PvP damage.
public sealed class DamageCalculator(IRandomProvider random, IMonsterLevelDamageService monsterLevelDamageService,
    IUpgradeBonusService upgradeBonus, IDodgeChanceService dodgeChance) : IDamageCalculator
{
    public DamageResult Calculate(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        var result = Roll(attacker, defender, skill);
        if (result.HitMode == SuPacketHitMode.Miss)
        {
            return result;
        }

        long damage = result.Damage;
        if (skill.FromHiding && defender.HiddenAttackerDamageTakenPercent != 0)
        {
            damage = Math.Max(1, damage * (100 + defender.HiddenAttackerDamageTakenPercent) / 100);
        }

        damage = damage * (100 + DamageModifiers.PinpointPercent(skill, defender)) / 100;
        damage += (long)skill.AmbushDamage + skill.StoredDamage + (defender.IsHidden ? attacker.HiddenTargetDamage : 0)
            + DamageModifiers.BuffStackDamage(skill, defender);
        return result with { Damage = (int)Math.Min(damage, int.MaxValue) };
    }

    private DamageResult Roll(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        attacker = BattleStatsProvider.WithSkillBonuses(attacker, skill);
        if (attacker.IsPlayer && defender.IsPlayer)
        {
            (attacker, defender) = PvpShellRolls.Apply(random, attacker, defender);
        }

        // Skill type 0=melee, 1=ranged, 2=magic, 3=special-class (class picks defence),
        // 5=same pattern as 3. NosTale uses this to decide which defence stat + which
        // of the attacker's (melee vs ranged) profiles applies.
        var context = AttackProfile.For(attacker, defender, skill);
        if (attacker.IsPlayer && defender.IsPlayer && PvpShellRolls.Dodges(random, attacker, defender, context.Kind))
        {
            return new DamageResult(0, SuPacketHitMode.Miss);
        }

        context.MonsterDefence = context.MonsterDefence * (100 - Math.Min(100, RollPercent(attacker.DefenceIgnoredChance, 0, 100) + skill.DefenceIgnoredPercent)) / 100;

        // Morale buff: Level diff + Morale buffs, used as a baseline addition to hit
        // rate and base damage.
        var morale = attacker.Morale;
        var defenderMorale = attacker.IgnoresEnemyMorale ? defender.Level : defender.Morale;

        // Dodge phase: only melee and ranged skills can miss, whoever casts them.
        if ((skill.Type == 0 || skill.Type == 1) && !defender.CannotDodge)
        {
            // Type 16 overrides this roll from both sides: subtype 11 on the attacker is "there
            // is a %s%% chance that every attack hits", subtype 21 on the defender is "always
            // dodge the target with a probability of %s%%".
            //
            // THE ORDER IS OURS, NOT THE FILE'S. When both are present and both roll, one has to
            // win, and nothing in BCard.dat says which: the attacker's guarantee goes first
            // because its sentence is the unconditional one. A rare intersection - subtype 21
            // appears on no skill at all, only on cards - but it had to be decided rather than
            // left to the order of two ifs.
            var alwaysHits = attacker.GuaranteedHitChance > 0
                && random.NextDouble() * 100 <= attacker.GuaranteedHitChance;

            if (!alwaysHits)
            {
                if (defender.GuaranteedDodgeChance > 0
                    && random.NextDouble() * 100 <= defender.GuaranteedDodgeChance)
                {
                    return new DamageResult(0, SuPacketHitMode.Miss);
                }

                var chance = dodgeChance.GetDodgeChance(context.MonsterDodge, context.MainHitRate);

                // RNG returns [0,100). A dodge lands if roll <= chance (chance is percent).
                if (random.NextDouble() * 100 <= chance)
                {
                    return new DamageResult(0, SuPacketHitMode.Miss);
                }
            }
        }

        if (attacker.IsPlayer)
        {
            return PlayerHit(attacker, defender, skill, context, morale - defenderMorale);
        }

        // Base damage roll from the selected (main) profile. + morale - defender level
        // gives a positive bias when attacker out-levels and damp when under-levelled.
        var attack = WithAttackSurge(attacker, RollBaseDamage(context.MainMinDmg, context.MainMaxDmg)
            + DamageModifiers.SkillAttackBonus(skill, context.Kind, attacker.Level));
        var baseDamage = attack + morale - defenderMorale;

        // Whichever side is ahead on upgrades gets the bonus: the defender's armour or the attacker's damage.
        var monsterDefence = context.MonsterDefence;
        var upgrade = context.MainUpgrade - defender.DefenceUpgrade;
        if (upgrade < 0)
        {
            monsterDefence += (int)(monsterDefence * upgradeBonus.GetUpgradeBonus(-upgrade));
        }
        else if (upgrade > 0)
        {
            baseDamage += (int)(baseDamage * upgradeBonus.GetUpgradeBonus(upgrade));
            attack += (int)(attack * upgradeBonus.GetUpgradeBonus(upgrade));
        }

        baseDamage -= monsterDefence;

        baseDamage = DamageModifiers.ByDistance(attacker, DamageModifiers.CloseRangePenalty(attacker, skill, context.Kind, baseDamage));

        var elementalDamage = ElementalDamage.Compute(attacker, defender, skill, attack);

        var criticalBonus = RollCriticalBonus(skill, context, attacker, defender);
        if (criticalBonus is { } bonus)
        {
            baseDamage += (int)(baseDamage * bonus);
        }

        var landed = Land(attacker, defender, context.Kind, ElementalDamage.HitElement(attacker, skill), Math.Max(0, baseDamage) + elementalDamage, criticalBonus != null);
        return defender.IsPlayer
            ? landed with { Damage = landed.Damage + monsterLevelDamageService.GetExtraDamage((byte)attacker.Level) }
            : landed;
    }

    // A player's attack is the class table, the weapon scaled by its upgrade over the target's
    // armour, a flat 15 and the skill's own attack bonus. The critical bonus scales that attack
    // against the defence, and the level difference is added after it. The elemental share grows
    // from the attack itself: the target's defence and level only cut the physical share. A monster of
    // level 45 or more takes off the same flat amount it adds to its own hits, critical or not.
    private DamageResult PlayerHit(CombatStats attacker, CombatStats defender, SkillInfo skill,
        AttackProfile context, int levelDifference)
    {
        var criticalBonus = RollCriticalBonus(skill, context, attacker, defender);
        // A critical hit rolls the upper half of the weapon's range.
        var lowestWeapon = criticalBonus == null ? context.MainWeaponMin : (context.MainWeaponMin + context.MainWeaponMax + 1) / 2;
        var weapon = RollBaseDamage(lowestWeapon, context.MainWeaponMax);
        // Signed: an attack debuff can take the rest below zero, and it must still count.
        var attack = RollSigned(context.MainMinDmg - context.MainWeaponMin, context.MainMaxDmg - context.MainWeaponMax);
        if (context.Kind == AttackKind.Magical)
        {
            // Magic bounds can be narrower than the weapon's own range, so the two rolls together
            // must not leave them.
            attack = Math.Clamp(weapon + attack, context.MainMinDmg, Math.Max(context.MainMinDmg, context.MainMaxDmg)) - weapon;
        }

        var defence = context.MonsterDefence;
        var upgrade = context.MainUpgrade - defender.DefenceUpgrade;
        if (upgrade < 0)
        {
            defence += (int)(defence * upgradeBonus.GetUpgradeBonus(-upgrade));
        }
        else if (upgrade > 0)
        {
            weapon += (int)(weapon * upgradeBonus.GetUpgradeBonus(upgrade));
        }

        attack += weapon + PlayerFlatAttack + DamageModifiers.SkillAttackBonus(skill, context.Kind, attacker.Level) + DamageModifiers.RaceAttackBonus(attacker, defender, skill);
        attack = WithAttackSurge(attacker, attack);
        attack = attack * (100 + skill.AttackPercent) / 100;

        var damage = DamageModifiers.ByDistance(attacker, DamageModifiers.CloseRangePenalty(attacker, skill, context.Kind, attack - defence));
        var elementalDamage = ElementalDamage.Compute(WithFairySurge(attacker), defender, skill, attack);

        if (criticalBonus is { } bonus)
        {
            damage += (int)(Math.Max(0, damage) * bonus);
        }

        var landed = Land(attacker, defender, context.Kind, ElementalDamage.HitElement(attacker, skill), Math.Max(0, damage + levelDifference) + elementalDamage, criticalBonus != null);
        return defender.IsMonster
            ? landed with { Damage = AtLeastAScratch(landed.Damage - monsterLevelDamageService.GetExtraDamage((byte)defender.Level)) }
            : landed;
    }

    // A hit that lands always does some damage: anything under 5 becomes 1 to 5.
    private int AtLeastAScratch(int damage) => damage < 5 ? random.Next(1, 6) : damage;

    private const int PlayerFlatAttack = 15;

    // The extra share of damage a critical adds, or null when the hit is not critical.
    private double? RollCriticalBonus(SkillInfo skill, AttackProfile context, CombatStats attacker, CombatStats defender)
    {
        if (context.Kind == AttackKind.Magical || attacker.CriticalChanceOverride == 0 || defender.CriticalReceivedChanceOverride == 0
            || (!CritsAsMarked(defender, skill)
                && random.NextDouble() * 100 > CriticalChance(context, attacker, defender) + DamageModifiers.RaceCriticalBonus(defender, skill)))
        {
            return null;
        }

        var received = defender.CriticalDamageReceived + RollPercent(defender.CriticalDamageReceivedChance, int.MinValue, int.MaxValue);
        var critHit = context.MainCritHit * (100 + received) / 100.0;
        return Math.Max(0, critHit) / 100.0;
    }

    private bool CritsAsMarked(CombatStats defender, SkillInfo skill) =>
        defender.CriticalFromSkills?.Any(mark => mark.SkillVnum == skill.SkillVnum && random.RollsPercent(mark.CriticalChance)) == true;

    // An override from either side replaces the stats; the higher one wins.
    private static int CriticalChance(AttackProfile context, CombatStats attacker, CombatStats defender) =>
        (attacker.CriticalChanceOverride, defender.CriticalReceivedChanceOverride) switch
        {
            (null, null) => context.MainCritChance + defender.CriticalReceivedChance,
            var (inflicted, received) => Math.Max(inflicted ?? 0, received ?? 0),
        };

    private DamageResult Land(CombatStats attacker, CombatStats defender, AttackKind kind, byte element, int damage, bool isCritical)
    {
        var totalDamage = RollChanceDamageTaken(attacker, defender, kind, element,
            RollChanceDamage(attacker, defender, element, DamageModifiers.ApplyDealtPercent(attacker, defender, damage)));
        if (isCritical)
        {
            totalDamage = totalDamage * (100 + attacker.FinalCriticalDamagePercent + defender.FinalCriticalDamageTakenPercent) / 100;
        }

        return new DamageResult(
            AtLeastAScratch(totalDamage),
            isCritical ? SuPacketHitMode.CriticalAttack : SuPacketHitMode.SuccessAttack,
            attacker.IsPlayer && attacker.OnyxDragonChance > 0 && random.NextDouble() * 100 < attacker.OnyxDragonChance);
    }

    private int RollChanceDamage(CombatStats attacker, CombatStats defender, byte element, int damage)
    {
        if (attacker.ChanceDamage == null)
        {
            return damage;
        }

        var percent = 0;
        foreach (var effect in attacker.ChanceDamage)
        {
            if (Applies(effect, attacker, defender, element) && random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        return (int)Math.Clamp((long)damage * (100 + percent) / 100, int.MinValue, int.MaxValue);
    }

    private static bool Applies(ChanceDamage effect, CombatStats attacker, CombatStats defender, byte element) => effect.Scope switch
    {
        ChanceDamageScope.ElementalHit => element != 0 && (effect.Element == 0 || effect.Element == element),
        ChanceDamageScope.MonsterOfSameOrHigherLevel => defender.IsMonster && defender.Level >= attacker.Level,
        ChanceDamageScope.MonsterOfHigherLevel => defender.IsMonster && defender.Level > attacker.Level,
        _ => true,
    };

    private int WithAttackSurge(CombatStats attacker, int attack) =>
        attack + (int)((long)attack * RollPercent(attacker.AttackPowerChance, 0, int.MaxValue) / 100);

    private CombatStats WithFairySurge(CombatStats attacker) => attacker.FairyElementChance is { Count: > 0 } chances
        ? attacker with { ElementRate = attacker.ElementRate + RollPercent(chances, int.MinValue, int.MaxValue) }
        : attacker;

    // The sum of the percentages whose chance rolled, kept within [min, max].
    private int RollPercent(IReadOnlyList<ChanceDamage>? effects, int min, int max)
    {
        var percent = 0;
        foreach (var effect in effects ?? [])
        {
            if (random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        return Math.Clamp(percent, min, max);
    }

    private int RollChanceDamageTaken(CombatStats attacker, CombatStats defender, AttackKind kind, byte element, int damage)
    {
        var percent = defender.DamageTakenPercent;
        foreach (var lowLevel in defender.LowLevelDamageTaken ?? [])
        {
            if ((lowLevel.Kind == null || lowLevel.Kind == kind) && attacker.Level < defender.Level + lowLevel.LevelMargin)
            {
                percent += lowLevel.Percent;
            }
        }

        foreach (var effect in defender.ChanceDamageTaken ?? [])
        {
            if ((effect.Kind == null || effect.Kind == kind) && (effect.Element == null || effect.Element == element)
                && random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        return (int)Math.Min((long)damage * Math.Max(0, 100 + percent) / 100, int.MaxValue);
    }

    public static AttackKind KindOf(SkillInfo skill, CharacterClassType attackerClass) =>
        KindOf(skill.Type, attackerClass, skill.UsesSecondaryWeapon);

    public static AttackKind KindOf(byte skillType, CharacterClassType attackerClass, bool usesSecondaryWeapon = false) => skillType switch
    {
        1 => AttackKind.Ranged,
        2 => AttackKind.Magical,
        3 or 5 => WeaponKind(attackerClass, usesSecondaryWeapon),
        _ => AttackKind.Melee,
    };

    // An archer's secondary weapon is a dagger; every other class shoots with its own.
    private static AttackKind WeaponKind(CharacterClassType attackerClass, bool secondary) => attackerClass switch
    {
        CharacterClassType.Archer => secondary ? AttackKind.Melee : AttackKind.Ranged,
        _ when secondary => AttackKind.Ranged,
        CharacterClassType.Mage => AttackKind.Magical,
        _ => AttackKind.Melee,
    };

    private int RollSigned(int min, int max) =>
        max <= min ? min : random.Next(min, max + 1);

    private int RollBaseDamage(int min, int max)
    {
        if (max <= min) return Math.Max(0, min);
        return random.Next(min, max + 1);
    }
}
