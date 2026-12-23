//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.ElementService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.GameObject.Services.BattleService.DamageSteps;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Runs a hit through the steps of DamageFormula, until one of them makes it miss.
public sealed class DamageCalculator(IRandomProvider random, IMonsterLevelDamageService monsterLevelDamageService,
    IUpgradeBonusService upgradeBonus, IDodgeChanceService dodgeChance,
    IMonsterMissChanceService monsterMissChance, IElementService elements) : IDamageCalculator
{
    private readonly DamageFormula _formula = new(random, monsterLevelDamageService, upgradeBonus, dodgeChance, monsterMissChance,
        elements);

    public DamageResult Calculate(CombatStats attacker, CombatStats defender, SkillInfo skill)
    {
        var roll = new DamageRoll(attacker, defender, skill);
        foreach (var step in attacker.IsPlayer ? _formula.PlayerHit : _formula.MonsterHit)
        {
            step.Apply(roll);
            if (roll.Missed)
            {
                break;
            }
        }

        return roll.Result;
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
}
