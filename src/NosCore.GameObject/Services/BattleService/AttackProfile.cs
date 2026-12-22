//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

internal struct AttackProfile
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
            MonsterDodge = defender.DefenceDodge,
            Kind = DamageCalculator.KindOf(skill, attacker.Class),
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
}
