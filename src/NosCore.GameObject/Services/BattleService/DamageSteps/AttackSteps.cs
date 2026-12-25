//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.ComponentModel;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

[Description("Rolls the weapon and the rest of the attack apart. A critical hit rolls the upper half of the weapon's range.")]
public sealed class PlayerAttackRoll(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var profile = roll.Profile;
        var lowestWeapon = roll.CriticalBonus == null ? profile.MainWeaponMin : (profile.MainWeaponMin + profile.MainWeaponMax + 1) / 2;
        roll.Weapon = profile.MainWeaponMax <= lowestWeapon ? Math.Max(0, lowestWeapon) : random.Next(lowestWeapon, profile.MainWeaponMax + 1);

        // Signed: an attack debuff can take the rest below zero, and it must still count.
        var min = profile.MainMinDmg - profile.MainWeaponMin;
        var max = profile.MainMaxDmg - profile.MainWeaponMax;
        roll.Attack = max <= min ? min : random.Next(min, max + 1);
        if (profile.Kind == AttackKind.Magical)
        {
            // Magic bounds can be narrower than the weapon's own range, so the two rolls together
            // must not leave them.
            roll.Attack = Math.Clamp(roll.Weapon + roll.Attack, profile.MainMinDmg, Math.Max(profile.MainMinDmg, profile.MainMaxDmg)) - roll.Weapon;
        }
    }
}

[Description("Whichever side is ahead on upgrades gets the bonus: the attacker's weapon or the target's armour, not the rest of its defence.")]
public sealed class WeaponUpgradeLead(IUpgradeBonusService upgradeBonus) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var lead = roll.Profile.MainUpgrade - roll.Defender.DefenceUpgrade;
        if (lead < 0)
        {
            roll.Profile.MonsterDefence += (int)(roll.Profile.MonsterArmour * upgradeBonus.GetUpgradeBonus(-lead));
        }
        else if (lead > 0)
        {
            roll.Weapon += (int)(roll.Weapon * upgradeBonus.GetUpgradeBonus(lead));
        }
    }
}

[Description("Adds the weapon, a flat 15, the skill's own attack and the attack against the target's race.")]
public sealed class AttackBonuses : IDamageStep
{
    private const int PlayerFlatAttack = 15;

    public void Apply(DamageRoll roll) =>
        roll.Attack += roll.Weapon + PlayerFlatAttack + roll.Attacker.SkillAttack.Of(roll.Profile.Kind)
            + DamageModifiers.RaceAttackBonus(roll.Attacker, roll.Defender);
}

[Description("Rolls the attack and adds the skill's own attack. A monster's skill of another kind than its basic attack uses 30% of the roll, and a pet's or partner's critical hit rolls the upper half.")]
public sealed class MonsterAttackRoll(IRandomProvider random) : IDamageStep
{
    private const int OtherKindAttackPercent = 30;

    public void Apply(DamageRoll roll)
    {
        var (min, max) = (roll.Profile.MainMinDmg, roll.Profile.MainMaxDmg);
        if (roll.CriticalBonus != null && roll.Attacker.IsMate)
        {
            min = (min + max + 1) / 2;
        }

        var attack = max <= min ? Math.Max(0, min) : random.Next(min, max + 1);
        if (roll.Attacker.OwnAttackKind is { } own && own != roll.Profile.Kind)
        {
            attack = attack * OtherKindAttackPercent / 100;
        }

        roll.Attack = attack + roll.Attacker.SkillAttack.Of(roll.Profile.Kind);
    }
}

[Description("Raises or lowers the whole attack by the attacker's percentages for its kind, in one sum.")]
public sealed class AttackPercent : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Attack = (int)((long)roll.Attack * (100 + roll.Attacker.AttackPercent.Of(roll.Profile.Kind)) / 100);
}

[Description("Raises the attack by each percentage whose chance rolls.")]
public sealed class AttackSurge(IRandomProvider random) : IDamageStep
{
    public void Apply(DamageRoll roll) =>
        roll.Attack += (int)((long)roll.Attack * random.RollPercent(roll.Attacker.AttackPowerChance, 0, int.MaxValue) / 100);
}

[Description("Raises the attack by its place in the combo and by what the caster's bar paid for.")]
public sealed class SkillAttackPercent : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Attack = roll.Attack * (100 + roll.Skill.AttackPercent) / 100;
}

[Description("Adds the attacker's level and morale to its attack and takes off the target's, so the elemental share follows them too. A monster's blow on a pet leaves them out.")]
public sealed class AttackLevelDifference : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Attack += roll.IsMonsterOnPet ? 0 : roll.LevelDifference;
}

[Description("The damage starts as the attack. What changes the attack later on only reaches the elemental share.")]
public sealed class AttackBecomesDamage : IDamageStep
{
    public void Apply(DamageRoll roll) => roll.Damage = roll.Attack;
}

[Description("Weakens or raises the attack by the target's percentages against weapons of a low upgrade, before its defence. The elemental share keeps the full attack.")]
public sealed class LowUpgradeAttacks : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var percent = 0;
        foreach (var low in roll.Defender.LowUpgradeAttack ?? [])
        {
            if ((low.Kind == null || low.Kind == roll.Profile.Kind) && roll.Profile.MainUpgrade <= roll.Defender.DefenceUpgrade + low.UpgradeMargin)
            {
                percent += low.Percent;
            }
        }

        roll.Damage = roll.Damage * Math.Max(0, 100 + percent) / 100;
    }
}

[Description("Whichever side is ahead on upgrades gets the bonus: the monster's attack or the target's armour, not the rest of its defence.")]
public sealed class MonsterUpgradeLead(IUpgradeBonusService upgradeBonus) : IDamageStep
{
    public void Apply(DamageRoll roll)
    {
        var lead = roll.Profile.MainUpgrade - roll.Defender.DefenceUpgrade;
        if (lead < 0)
        {
            roll.Profile.MonsterDefence += (int)(roll.Profile.MonsterArmour * upgradeBonus.GetUpgradeBonus(-lead));
        }
        else if (lead > 0)
        {
            roll.Attack += (int)(roll.Attack * upgradeBonus.GetUpgradeBonus(lead));
        }
    }
}
