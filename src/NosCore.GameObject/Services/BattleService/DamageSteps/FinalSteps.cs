//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.ComponentModel;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

[Description("Adds every percentage that always applies, in one sum: all hits, bosses, monsters, Sealed Vessels, races and targets low on HP.")]
public sealed class DamageDealtPercent : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = DamageModifiers.ApplyDealtPercent(roll.Attacker, roll.Defender, (int)roll.Damage);
}

[Description("Adds the attacker's percentages whose chance rolls, in one sum.")]
public sealed class DamageDealtChances(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Attacker.ChanceDamage is not { } effects)
        {
            return;
        }

        var percent = 0;
        foreach (var effect in effects)
        {
            if (Applies(effect, roll) && random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        roll.Damage = Math.Clamp(roll.Damage * (100 + percent) / 100, int.MinValue, int.MaxValue);
    }

    private static bool Applies(ChanceDamage effect, DamageRoll roll) => effect.Scope switch
    {
        ChanceDamageScope.ElementalHit => roll.Element != 0 && (effect.Element == 0 || effect.Element == roll.Element),
        ChanceDamageScope.MonsterOfSameOrHigherLevel => roll.Defender.IsMonster && roll.Defender.Level >= roll.Attacker.Level,
        ChanceDamageScope.MonsterOfHigherLevel => roll.Defender.IsMonster && roll.Defender.Level > roll.Attacker.Level,
        _ => true,
    };
}

[Description("Adds the target's percentages of damage taken, sure ones and rolled ones, in one sum.")]
public sealed class DamageTakenPercent(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var kind = roll.Profile.Kind;
        var percent = roll.Defender.DamageTakenPercent;
        foreach (var lowLevel in roll.Defender.LowLevelDamageTaken ?? [])
        {
            if ((lowLevel.Kind == null || lowLevel.Kind == kind) && roll.Attacker.Level < roll.Defender.Level + lowLevel.LevelMargin)
            {
                percent += lowLevel.Percent;
            }
        }

        foreach (var effect in roll.Defender.ChanceDamageTaken ?? [])
        {
            if ((effect.Kind == null || effect.Kind == kind) && (effect.Element == null || effect.Element == roll.Element)
                && random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        roll.Damage = Math.Min(roll.Damage * Math.Max(0, 100 + percent) / 100, int.MaxValue);
    }
}

[Description("On a critical hit, adds what both sides change in its final damage.")]
public sealed class FinalCriticalPercent : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.CriticalBonus != null)
        {
            roll.Damage = (int)roll.Damage * (100 + roll.Attacker.FinalCriticalDamagePercent + roll.Defender.FinalCriticalDamageTakenPercent) / 100;
        }
    }
}

[Description("A landed blow under 5 does 1 to 5 instead.")]
public sealed class WeakestBlow(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = random.AtLeastAScratch(roll.Damage);
}

[Description("Rolls whether an Onyx Dragon strikes again.")]
public sealed class OnyxDragonCall(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll) =>
        roll.OnyxDragon = roll.Attacker.OnyxDragonChance > 0 && random.NextDouble() * 100 < roll.Attacker.OnyxDragonChance;
}

[Description("A monster takes the flat amount its level gives off the blows of players, pets and partners, which still do 1 to 5 at least.")]
public sealed class MonsterLevelProtection(IRandomProvider random, IMonsterLevelDamageService monsterLevelDamage) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Defender.IsMonster && (roll.Attacker.IsPlayer || roll.Attacker.IsMate))
        {
            roll.Damage = random.AtLeastAScratch(roll.Damage - monsterLevelDamage.GetExtraDamage((byte)roll.Defender.Level));
        }
    }
}

[Description("Against a player, adds the flat amount the monster's level gives, critical or not.")]
public sealed class MonsterLevelDamage(IMonsterLevelDamageService monsterLevelDamage) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Defender.IsPlayer)
        {
            roll.Damage += monsterLevelDamage.GetExtraDamage((byte)roll.Attacker.Level);
        }
    }
}

[Description("Changes the damage of an attack made from hiding by what the target has against it, down to 1.")]
public sealed class HiddenAttackerPercent : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Skill.FromHiding && roll.Defender.HiddenAttackerDamageTakenPercent != 0)
        {
            roll.Damage = Math.Max(1, roll.Damage * (100 + roll.Defender.HiddenAttackerDamageTakenPercent) / 100);
        }
    }
}

[Description("Raises a pinpoint attack on a target with pierced armour.")]
public sealed class PinpointPercent : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = roll.Damage * (100 + DamageModifiers.PinpointPercent(roll.Skill, roll.Defender)) / 100;
}

[Description("Raises a follow-up skill's damage by what the target takes more from combos.")]
public sealed class ComboPercent : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Skill.IsFollowUp)
        {
            roll.Damage = roll.Damage * (100 + roll.Defender.ComboDamageTakenPercent) / 100;
        }
    }
}

[Description("Adds the damage nothing scales: ambush, stored damage, hidden targets and the cards the target bears.")]
public sealed class FlatDamage : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage += (long)roll.Skill.AmbushDamage + roll.Skill.StoredDamage
        + (roll.Defender.IsHidden ? roll.Attacker.HiddenTargetDamage : 0) + DamageModifiers.BuffStackDamage(roll.Skill, roll.Defender);
}
