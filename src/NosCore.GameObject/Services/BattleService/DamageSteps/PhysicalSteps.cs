//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using System;
using System.ComponentModel;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

[Description("Takes the defence off the damage.")]
public sealed class DefenceTakenOff : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage -= roll.Profile.MonsterDefence;
}

[Description("A ranged hit at close range keeps 70%, then the percentage per cell of distance applies.")]
public sealed class Distance : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = DamageModifiers.ByDistance(roll.Attacker,
        DamageModifiers.CloseRangePenalty(roll.Attacker, roll.Profile.Kind, (int)roll.Damage));
}

[Description("Adds the points whose chance rolls to the worn fairy's element, for this hit.")]
public sealed class FairySurge(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.Attacker.FairyElementChance is { Count: > 0 } chances)
        {
            roll.Attacker = roll.Attacker with { ElementRate = roll.Attacker.ElementRate + random.RollPercent(chances, int.MinValue, int.MaxValue) };
        }
    }
}

[Description("Works out the elemental share from the attack, so the target's defence and level never cut it.")]
public sealed class ElementShare(IElementService elements) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        roll.Element = ElementalDamage.HitElement(roll.Attacker, roll.Skill);
        roll.ElementalDamage = ElementalDamage.Compute(roll.Attacker, roll.Defender, roll.Skill, roll.Attack, elements);
    }
}

[Description("Changes the elemental share by the target's percentages of elemental damage taken whose chance rolls, in one sum.")]
public sealed class ElementTakenPercent(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.ElementalDamage == 0 || roll.Defender.ElementalDamageTaken is not { } effects)
        {
            return;
        }

        var percent = 0;
        foreach (var effect in effects)
        {
            if ((effect.Element == null || effect.Element == roll.Element) && random.NextDouble() * 100 < effect.Chance)
            {
                percent += effect.Percent;
            }
        }

        roll.ElementalDamage = (int)Math.Clamp((long)roll.ElementalDamage * Math.Max(0, 100 + percent) / 100, 0, int.MaxValue);
    }
}

[Description("Adds the critical bonus. The elemental share is not part of it.")]
public sealed class CriticalBonus : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.CriticalBonus is { } bonus)
        {
            roll.Damage += (int)(Math.Max(0, roll.Damage) * bonus);
        }
    }
}

[Description("Changes the physical part of the hit by the target's percentage of damage taken. The critical bonus, the levels and the elemental share are not part of it.")]
public sealed class PhysicalDamageTaken : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var physical = Math.Max(0, roll.Damage) / (1 + (roll.CriticalBonus ?? 0));
        roll.Damage += (int)(physical * Math.Max(-100, roll.Defender.PhysicalDamageTakenPercent.Of(roll.Profile.Kind)) / 100);
    }
}

[Description("Adds the attacker's level and morale and takes off the target's.")]
public sealed class LevelDifference : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage += roll.LevelDifference;
}

[Description("A blow whose own damage is under 5 does 1 to 5 before its elemental share is added.")]
public sealed class WeakestBlowUnderElement(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        if (roll.ElementalDamage > 0)
        {
            roll.Damage = random.AtLeastAScratch(roll.Damage);
        }
    }
}

[Description("Adds the elemental share to whatever is left of the damage.")]
public sealed class ElementAdded : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = Math.Max(0, roll.Damage) + roll.ElementalDamage;
}
