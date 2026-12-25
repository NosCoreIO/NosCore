//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public struct AttackProfile
{
    public int MainMinDmg;
    public int MainMaxDmg;
    public int MainHitRate;
    public int MainCritChance;
    public int MainCritHit;
    public int MainUpgrade;
    public int MonsterDefence;
    // The part of MonsterDefence that the target's armour gives.
    public int MonsterArmour;
    public int MonsterDodge;
    public int MainWeaponMin;
    public int MainWeaponMax;
    public AttackKind Kind;

    // Which of the attacker's profiles (melee or ranged) and which of the defender's stats a skill
    // uses, from its type.
    public static AttackProfile For(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        // Defaults point at the melee profile; overridden below per skill.Type.
        var ctx = new AttackProfile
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
            MonsterArmour = defender.ArmourDefence,
            MonsterDodge = defender.DefenceDodge,
            Kind = DamageCalculator.KindOf(skill, attacker.Class),
        };

        void UseMagic()
        {
            ctx.MainMinDmg = attacker.MinMagic ?? attacker.MinHit;
            ctx.MainMaxDmg = attacker.MaxMagic ?? attacker.MaxHit;
            ctx.MonsterDefence = defender.MagicDefence;
            ctx.MonsterArmour = defender.ArmourMagicDefence;
        }

        void UseSecondary()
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

        if (!attacker.IsPlayer && ctx.Kind == AttackKind.Ranged) UseSecondary();

        switch (skill.Type)
        {
            case 0: // melee
                if (skill.UsesSecondaryWeapon) UseSecondary();
                ctx.MonsterDefence = defender.Defence;
                ctx.MonsterArmour = defender.ArmourDefence;
                ctx.MonsterDodge = defender.DefenceDodge;
                break;
            case 1: // ranged
                if (skill.UsesSecondaryWeapon) UseSecondary();
                // A swordsman aims with the crossbow even when the skill strikes with the sword's damage.
                else if (attacker.Class == CharacterClassType.Swordsman) ctx.MainHitRate = attacker.DistanceRate;
                ctx.MonsterDefence = defender.DistanceDefence;
                ctx.MonsterArmour = defender.ArmourDistanceDefence;
                ctx.MonsterDodge = defender.DistanceDefenceDodge;
                break;
            case 2: // magic — no dodge, no crit (handled in caller)
                UseMagic();
                ctx.MonsterDodge = 0;
                break;
            case 3: // the kind of attack the class makes with the weapon the skill is fired with
            case 5:
                if (skill.UsesSecondaryWeapon) UseSecondary();
                switch (ctx.Kind)
                {
                    case AttackKind.Ranged:
                        ctx.MonsterDefence = defender.DistanceDefence;
                        ctx.MonsterArmour = defender.ArmourDistanceDefence;
                        ctx.MonsterDodge = defender.DistanceDefenceDodge;
                        break;
                    case AttackKind.Magical:
                        UseMagic();
                        break;
                }
                break;
        }

        // Packet traces show a weapon weakened past +0 hitting like one without upgrades, never worse.
        ctx.MainUpgrade = Math.Max(0, ctx.MainUpgrade);
        return ctx;
    }
}
