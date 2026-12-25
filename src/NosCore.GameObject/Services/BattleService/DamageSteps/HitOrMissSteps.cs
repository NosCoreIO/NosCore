//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.ComponentModel;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

[Description("Adds what the skill carries for its own hit to the attacker's stats.")]
public sealed class SkillOwnEffects : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Attacker = BattleStatsProvider.ForSkill(roll.Attacker, roll.Skill);
}

[Description("Between players, applies both shells to the attack, defence, dodge and resistances.")]
public sealed class PvpShells(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.IsPvp)
        {
            (roll.Attacker, roll.Defender) = PvpShellRolls.Apply(random, roll.Attacker, roll.Defender);
        }
    }
}

[Description("Picks the attack (melee, ranged or magic) and the defence it meets from the skill's type.")]
public sealed class WeaponAndDefence : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Profile = AttackProfile.For(roll.Attacker, roll.Defender, roll.Skill);
}

[Description("Between players, the armour shell's chance to dodge. It works on magic too.")]
public sealed class PvpShellDodge(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll) =>
        roll.Missed = roll.IsPvp && PvpShellRolls.Dodges(random, roll.Attacker, roll.Defender, roll.Profile.Kind);
}

[Description("Takes the ignored percentage off the defence.")]
public sealed class IgnoredDefence(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var ignored = random.RollPercent(roll.Attacker.DefenceIgnoredChance, 0, 100) + roll.Skill.DefenceIgnoredPercent;
        var kept = 100 - Math.Min(100, ignored);
        roll.Profile.MonsterDefence = roll.Profile.MonsterDefence * kept / 100;
        roll.Profile.MonsterArmour = roll.Profile.MonsterArmour * kept / 100;
    }
}

[Description("Melee and ranged skills can miss, and always do when the attacker cannot hit: the attacker's guaranteed hit rolls first, then the target's guaranteed dodge, then hit rate against dodge, and against a monster one level against the other.")]
public sealed class Dodge(IRandomProvider random, IDodgeChanceService dodgeChance, IMonsterMissChanceService monsterMissChance) : IDamageStep
{
    public void Apply(DamageRoll roll) =>
        MissRoll.Apply(random, roll, roll.Defender.IsMonster
            ? monsterMissChance.GetMissChance(roll.Profile.MonsterDodge, roll.Profile.MainHitRate, roll.Attacker.Level, roll.Defender.Level)
            : dodgeChance.GetDodgeChance(roll.Profile.MonsterDodge, roll.Profile.MainHitRate));
}

[Description("Melee and ranged skills can miss, and always do when the attacker cannot hit: the attacker's guaranteed hit rolls first, then the target's guaranteed dodge, then hit rate against dodge and one level against the other.")]
public sealed class MonsterMiss(IRandomProvider random, IMonsterMissChanceService missChance) : IDamageStep
{
    public void Apply(DamageRoll roll) => MissRoll.Apply(random, roll,
        missChance.GetMissChance(roll.Profile.MonsterDodge, roll.Profile.MainHitRate, roll.Attacker.Level, roll.Defender.Level));
}

internal static class MissRoll
{
    public static void Apply(IRandomProvider random, DamageRoll roll, double missChance)
    {
        if (roll.Attacker.PhysicalAttacksMiss && roll.Profile.Kind != AttackKind.Magical)
        {
            roll.Missed = true;
            return;
        }

        if (roll.Skill.Type > 1 || roll.Defender.CannotDodge)
        {
            return;
        }

        // The data does not say which guarantee wins when both roll. The attacker's goes first because its
        // sentence is the unconditional one.
        if (roll.Attacker.GuaranteedHitChance > 0 && random.NextDouble() * 100 <= roll.Attacker.GuaranteedHitChance)
        {
            return;
        }

        roll.Missed = (roll.Defender.GuaranteedDodgeChance > 0 && random.NextDouble() * 100 <= roll.Defender.GuaranteedDodgeChance)
            || random.NextDouble() * 100 <= missChance;
    }
}
