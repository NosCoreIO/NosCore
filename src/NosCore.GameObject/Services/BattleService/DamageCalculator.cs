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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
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
    // Element matchup boosts: attackerElement x defenderElement → multiplier. 0 means
    // "no element".
    private static readonly double[,] ElementalBoost =
    {
        //            none  fire water light dark
        /* none */  { 1.0,  1.0, 1.0, 1.0,  1.0  },
        /* fire */  { 1.3,  1.0, 2.0, 1.0,  1.5  },
        /* water */ { 1.3,  2.0, 1.0, 1.5,  1.0  },
        /* light */ { 1.3,  1.5, 1.0, 1.0,  3.0  },
        /* dark */  { 1.3,  1.0, 1.5, 3.0,  1.0  },
    };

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

        damage += skill.AmbushDamage + (defender.IsHidden ? attacker.HiddenTargetDamage : 0)
            + BuffStackDamage(skill, defender);
        return result with { Damage = (int)Math.Min(damage, int.MaxValue) };
    }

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

    private DamageResult Roll(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        attacker = BattleStatsProvider.WithSkillBonuses(attacker, skill);
        if (attacker.IsPlayer && defender.IsPlayer)
        {
            (attacker, defender) = WithPvpShell(attacker, defender);
        }

        // Skill type 0=melee, 1=ranged, 2=magic, 3=special-class (class picks defence),
        // 5=same pattern as 3. NosTale uses this to decide which defence stat + which
        // of the attacker's (melee vs ranged) profiles applies.
        var context = SelectAttackContext(attacker, defender, skill);
        if (attacker.IsPlayer && defender.IsPlayer && DodgesPvpHit(attacker, defender, context.Kind))
        {
            return new DamageResult(0, SuPacketHitMode.Miss);
        }

        context.MonsterDefence = context.MonsterDefence * (100 - RollPercent(attacker.DefenceIgnoredChance, 0, 100)) / 100;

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
        var attack = RollBaseDamage(context.MainMinDmg, context.MainMaxDmg);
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

        baseDamage = ByDistance(attacker, CloseRangePenalty(attacker, skill, baseDamage));

        var elementalDamage = ComputeElementalDamage(attacker, defender, skill, attack);

        var criticalBonus = RollCriticalBonus(skill, context, attacker, defender);
        if (criticalBonus is { } bonus)
        {
            baseDamage += (int)(baseDamage * bonus);
        }

        var landed = Land(attacker, defender, context.Kind, HitElement(attacker, skill), Math.Max(0, baseDamage) + elementalDamage, criticalBonus != null);
        return defender.IsPlayer
            ? landed with { Damage = landed.Damage + monsterLevelDamageService.GetExtraDamage((byte)attacker.Level) }
            : landed;
    }

    // A player's attack is the class table, the weapon scaled by its upgrade over the target's
    // armour, a flat 15 and the skill's own attack bonus. The critical bonus scales that attack
    // against the defence, and the level difference is added after it. The elemental share grows
    // from the attack itself: the target's defence and level only cut the physical share.
    private DamageResult PlayerHit(CombatStats attacker, CombatStats defender, SkillInfo skill,
        AttackContext context, int levelDifference)
    {
        var weapon = RollBaseDamage(context.MainWeaponMin, context.MainWeaponMax);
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

        attack += weapon + PlayerFlatAttack + SkillAttackBonus(skill, context.Kind, attacker.Level) + RaceAttackBonus(attacker, defender, skill);

        var damage = ByDistance(attacker, CloseRangePenalty(attacker, skill, attack - defence));
        var elementalDamage = ComputeElementalDamage(WithFairySurge(attacker), defender, skill, attack);

        var criticalBonus = RollCriticalBonus(skill, context, attacker, defender);
        if (criticalBonus is { } bonus)
        {
            damage += (int)(Math.Max(0, damage) * bonus);
        }

        return Land(attacker, defender, context.Kind, HitElement(attacker, skill), Math.Max(0, damage + levelDifference) + elementalDamage, criticalBonus != null);
    }

    private const int PlayerFlatAttack = 15;

    // The extra share of damage a critical adds, or null when the hit is not critical.
    private double? RollCriticalBonus(SkillInfo skill, AttackContext context, CombatStats attacker, CombatStats defender)
    {
        if (context.Kind == AttackKind.Magical || attacker.CriticalChanceOverride == 0 || defender.CriticalReceivedChanceOverride == 0
            || random.NextDouble() * 100 > CriticalChance(context, attacker, defender) + RaceCriticalBonus(defender, skill))
        {
            return null;
        }

        var received = defender.CriticalDamageReceived + RollPercent(defender.CriticalDamageReceivedChance, int.MinValue, int.MaxValue);
        var critHit = context.MainCritHit * (100 + received) / 100.0;
        return Math.Max(0, critHit) / 100.0;
    }

    // An override from either side replaces the stats; the higher one wins.
    private static int CriticalChance(AttackContext context, CombatStats attacker, CombatStats defender) =>
        (attacker.CriticalChanceOverride, defender.CriticalReceivedChanceOverride) switch
        {
            (null, null) => context.MainCritChance + defender.CriticalReceivedChance,
            var (inflicted, received) => Math.Max(inflicted ?? 0, received ?? 0),
        };

    private static int RaceCriticalBonus(CombatStats defender, SkillInfo skill)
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

    // A hit that lands always does some damage: anything under 5 becomes 1 to 5.
    private DamageResult Land(CombatStats attacker, CombatStats defender, AttackKind kind, byte element, int damage, bool isCritical)
    {
        var totalDamage = RollChanceDamageTaken(attacker, defender, kind, element,
            RollChanceDamage(attacker, defender, element, ApplyRaceDamage(attacker, defender, damage)));
        if (isCritical)
        {
            totalDamage = totalDamage * (100 + attacker.FinalCriticalDamagePercent + defender.FinalCriticalDamageTakenPercent) / 100;
        }

        if (totalDamage < 5)
        {
            totalDamage = random.Next(1, 6);
        }

        return new DamageResult(
            Math.Max(1, totalDamage),
            isCritical ? SuPacketHitMode.CriticalAttack : SuPacketHitMode.SuccessAttack,
            attacker.IsPlayer && attacker.OnyxDragonChance > 0 && random.NextDouble() * 100 < attacker.OnyxDragonChance);
    }

    private static int ApplyRaceDamage(CombatStats attacker, CombatStats defender, int damage)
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

    // Only a skill of the attacker's own element carries it, as in ComputeElementalDamage.
    private static byte HitElement(CombatStats attacker, SkillInfo skill) =>
        skill.Element != 0 && skill.Element == attacker.Element ? attacker.Element : (byte)0;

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

    // Gear and buffs reach the stats; a learned upgrade skill's card rides on the skill it upgrades.
    private static int RaceAttackBonus(CombatStats attacker, CombatStats defender, SkillInfo skill)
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

    private static int SkillAttackBonus(SkillInfo skill, AttackKind kind, int level) =>
        AttackBonus(skill.BCards, kind, level) + AttackBonus(skill.ChargeBCards ?? [], kind, level);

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

    public static AttackKind KindOf(SkillInfo skill, CharacterClassType attackerClass) => KindOf(skill.Type, attackerClass);

    public static AttackKind KindOf(byte skillType, CharacterClassType attackerClass) => skillType switch
    {
        1 => AttackKind.Ranged,
        2 => AttackKind.Magical,
        3 or 5 => attackerClass switch
        {
            CharacterClassType.Archer => AttackKind.Ranged,
            CharacterClassType.Mage => AttackKind.Magical,
            _ => AttackKind.Melee,
        },
        _ => AttackKind.Melee,
    };

    // Selects which attacker profile (melee/ranged) and which defender stat applies
    // from the skill type. Returns all values by struct.
    private static AttackContext SelectAttackContext(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        // Defaults point at the melee profile; overridden below per skill.Type.
        var ctx = new AttackContext
        {
            MainMinDmg = attacker.MinHit,
            MainMaxDmg = attacker.MaxHit,
            MainHitRate = attacker.HitRate,
            MainCritChance = attacker.CriticalChance,
            MainCritHit = attacker.CriticalRate,
            MainUpgrade = attacker.MeleeUpgrade,
            MainWeaponMin = attacker.WeaponMinHit,
            MainWeaponMax = attacker.WeaponMaxHit,
            MonsterDefence = defender.Defence,
            MonsterDodge = defender.DefenceDodge,
            Kind = KindOf(skill, attacker.Class),
        };

        void UseMagic()
        {
            ctx.MainMinDmg = attacker.MinMagic ?? attacker.MinHit;
            ctx.MainMaxDmg = attacker.MaxMagic ?? attacker.MaxHit;
            ctx.MonsterDefence = defender.MagicDefence;
        }

        void UseRanged()
        {
            ctx.MainMinDmg = attacker.MinDistance;
            ctx.MainMaxDmg = attacker.MaxDistance;
            ctx.MainHitRate = attacker.DistanceRate;
            ctx.MainCritChance = attacker.DistanceCriticalChance;
            ctx.MainCritHit = attacker.DistanceCriticalRate;
            ctx.MainUpgrade = attacker.RangedUpgrade;
            ctx.MainWeaponMin = attacker.WeaponMinDistance;
            ctx.MainWeaponMax = attacker.WeaponMaxDistance;
        }

        switch (skill.Type)
        {
            case 0: // melee
                if (skill.UsesSecondaryWeapon) UseRanged();
                ctx.MonsterDefence = defender.Defence;
                ctx.MonsterDodge = defender.DefenceDodge;
                break;
            case 1: // ranged
                if (skill.UsesSecondaryWeapon) UseRanged();
                ctx.MonsterDefence = defender.DistanceDefence;
                ctx.MonsterDodge = defender.DistanceDefenceDodge;
                break;
            case 2: // magic — no dodge, no crit (handled in caller)
                UseMagic();
                ctx.MonsterDodge = 0;
                break;
            case 3: // class-typed (self skills that scale off class)
            case 5:
                switch (attacker.Class)
                {
                    case CharacterClassType.Archer:
                        UseRanged();
                        ctx.MonsterDefence = defender.DistanceDefence;
                        ctx.MonsterDodge = defender.DistanceDefenceDodge;
                        break;
                    case CharacterClassType.Mage:
                        UseMagic();
                        break;
                    default:
                        ctx.MonsterDefence = defender.Defence;
                        ctx.MonsterDodge = defender.DefenceDodge;
                        break;
                }
                break;
        }

        return ctx;
    }

    private int RollSigned(int min, int max) =>
        max <= min ? min : random.Next(min, max + 1);

    private int RollBaseDamage(int min, int max)
    {
        if (max <= min) return Math.Max(0, min);
        return random.Next(min, max + 1);
    }

    // A ranged hit on a target in the same or a neighbouring cell keeps 70% of what gets past the
    // defence, rounded up, unless the skill or the attacker's cards waive it (16/31).
    private static int CloseRangePenalty(CombatStats attacker, SkillInfo skill, int damage) =>
        skill.Type == 1 && attacker.TargetDistance <= 1 && !attacker.NoCloseRangePenalty
            && !skill.BCards.Any(b => b.Effect() == BCardEffect.GuarantedDodgeRangedAttackNoPenalty)
            ? (int)Math.Ceiling(damage * 0.7)
            : damage;

    private static int ByDistance(CombatStats attacker, int damage) =>
        attacker.DamagePerCellPercent == 0 || attacker.TargetDistance == int.MaxValue || damage <= 0
            ? damage
            : (int)((long)damage * Math.Max(0, 100 + attacker.DamagePerCellPercent * attacker.TargetDistance) / 100);

    private static int ComputeElementalDamage(CombatStats attacker, CombatStats defender, SkillInfo skill, int attack)
    {
        if (skill.Element == 0)
        {
            return 0;
        }
        if (skill.Element != attacker.Element)
        {
            return 0;
        }

        var attackElement = attacker.Element;
        var elementalBoost = ElementalBoost[Math.Min(attackElement, (byte)4), Math.Min(defender.Element, (byte)4)];

        // The defender's own resistance, plus what the attacker does to it (type 14). A
        // "reduces the enemy's fire resistance by 20" arrives as -20, so the two simply add.
        var monsterResistance = attackElement switch
        {
            1 => defender.FireResistance + attacker.EnemyFireResistance,
            2 => defender.WaterResistance + attacker.EnemyWaterResistance,
            3 => defender.LightResistance + attacker.EnemyLightResistance,
            4 => defender.DarkResistance + attacker.EnemyDarkResistance,
            _ => 0,
        };

        var elementalDamage = (attack + 100) * ((attacker.ElementRate + attacker.ElementRateSp) / 100.0);
        elementalDamage = elementalDamage / 100.0 * (100 - monsterResistance) * elementalBoost * (100 + attacker.ElementPercent) / 100.0;
        return (int)Math.Max(0, elementalDamage);
    }

    // Each "ignores ... resistance in PvP" option works one hit in four.
    private const int IgnoreResistanceChance = 25;

    // "Increases PvP damage by %s%% with a probability of 15%%".
    private const int OccasionalDamageChance = 15;

    // The armour shell's dodge works on magic too, and gives way to the attacker's "always hit"
    // weapon shell option the way the type 16 dodge gives way to the type 16 hit.
    private bool DodgesPvpHit(CombatStats attacker, CombatStats defender, AttackKind kind)
    {
        var chance = defender.PvpShell.DodgeChance(kind);
        return chance > 0 && !attacker.PvpShell.AlwaysHits && random.NextDouble() * 100 < chance;
    }

    private (CombatStats Attacker, CombatStats Defender) WithPvpShell(CombatStats attacker, CombatStats defender)
    {
        var shell = attacker.PvpShell;
        var defenceIncrease = defender.PvpShell.DefenceIncrease;
        int Reduced(int defence) =>
            defence * (100 + defenceIncrease) / 100 * Math.Max(0, 100 - shell.EnemyDefenceReduction) / 100;
        int Resistance(int resistance, bool ignores) =>
            ignores && random.NextDouble() * 100 < IgnoreResistanceChance ? 0 : resistance;

        return (
            attacker with
            {
                EnemyFireResistance = attacker.EnemyFireResistance + shell.EnemyFireResistance,
                EnemyWaterResistance = attacker.EnemyWaterResistance + shell.EnemyWaterResistance,
                EnemyLightResistance = attacker.EnemyLightResistance + shell.EnemyLightResistance,
                EnemyDarkResistance = attacker.EnemyDarkResistance + shell.EnemyDarkResistance,
                GuaranteedHitChance = shell.AlwaysHits ? 100 : attacker.GuaranteedHitChance,
                ChanceDamage = shell.OccasionalDamagePercent > 0
                    ? [.. attacker.ChanceDamage ?? [], new ChanceDamage(OccasionalDamageChance, shell.OccasionalDamagePercent)]
                    : attacker.ChanceDamage,
            },
            defender with
            {
                DefenceDodge = defender.DefenceDodge * Math.Max(0, 100 + defender.PvpDodgePercent) / 100,
                DistanceDefenceDodge = defender.DistanceDefenceDodge * Math.Max(0, 100 + defender.PvpDodgePercent) / 100,
                Defence = Reduced(defender.Defence),
                DistanceDefence = Reduced(defender.DistanceDefence),
                MagicDefence = Reduced(defender.MagicDefence),
                FireResistance = Resistance(defender.FireResistance, shell.IgnoresFireResistance),
                WaterResistance = Resistance(defender.WaterResistance, shell.IgnoresWaterResistance),
                LightResistance = Resistance(defender.LightResistance, shell.IgnoresLightResistance),
                DarkResistance = Resistance(defender.DarkResistance, shell.IgnoresDarkResistance),
            });
    }

    private struct AttackContext
    {
        public int MainMinDmg;
        public int MainMaxDmg;
        public int MainHitRate;
        public int MainCritChance;
        public int MainCritHit;
        public int MainUpgrade;
        public int MonsterDefence;
        public int MonsterDodge;
        public int MainWeaponMin;
        public int MainWeaponMax;
        public AttackKind Kind;
    }
}
