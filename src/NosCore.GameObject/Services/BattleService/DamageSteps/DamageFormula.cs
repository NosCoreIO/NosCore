//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using System.Collections.Generic;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

// The whole formula, in order. A new bonus joins the step it belongs to or gets a step of its own here.
public sealed class DamageFormula(IRandomProvider random, IMonsterLevelDamageService monsterLevelDamage,
    IUpgradeBonusService upgradeBonus, IDodgeChanceService dodgeChance,
    IMonsterMissChanceService monsterMissChance, IElementService elements)
{
    public IReadOnlyList<IDamageStep> PlayerHit { get; } =
    [
        new SkillOwnEffects(),
        new PvpShells(random),
        new WeaponAndDefence(),
        new PvpShellDodge(random),
        new IgnoredDefence(random),
        new Dodge(random, dodgeChance, monsterMissChance),
        new CriticalRoll(random),
        new PlayerAttackRoll(random),
        new WeaponUpgradeLead(upgradeBonus),
        new AttackBonuses(),
        new AttackPercent(),
        new AttackSurge(random),
        new SkillAttackPercent(),
        new AttackBecomesDamage(),
        new LowUpgradeAttacks(),
        new DefenceTakenOff(),
        new Distance(),
        new FairySurge(random),
        new ElementShare(elements),
        new ElementTakenPercent(random),
        new CriticalBonus(),
        new PhysicalDamageTaken(),
        new LevelDifference(),
        new ElementAdded(),
        new DamageDealtPercent(),
        new DamageDealtChances(random),
        new DamageTakenPercent(random),
        new FinalCriticalPercent(),
        new WeakestBlow(random),
        new OnyxDragonCall(random),
        new MonsterLevelProtection(random, monsterLevelDamage),
        new HiddenAttackerPercent(),
        new PinpointPercent(),
        new ComboPercent(),
        new FlatDamage(),
    ];

    // Monsters, NPCs and NosMates.
    public IReadOnlyList<IDamageStep> MonsterHit { get; } =
    [
        new SkillOwnEffects(),
        new WeaponAndDefence(),
        new IgnoredDefence(random),
        new MonsterMiss(random, monsterMissChance),
        new CriticalRoll(random),
        new MonsterAttackRoll(random),
        new AttackPercent(),
        new AttackSurge(random),
        new AttackLevelDifference(),
        new MonsterUpgradeLead(upgradeBonus),
        new AttackBecomesDamage(),
        new LowUpgradeAttacks(),
        new DefenceTakenOff(),
        new Distance(),
        new ElementShare(elements),
        new CriticalBonus(),
        new PhysicalDamageTaken(),
        new WeakestBlowUnderElement(random),
        new ElementTakenPercent(random),
        new ElementAdded(),
        new DamageDealtPercent(),
        new DamageDealtChances(random),
        new MonsterLevelDamage(monsterLevelDamage),
        new DamageTakenPercent(random),
        new FinalCriticalPercent(),
        new WeakestBlow(random),
        new MonsterLevelProtection(random, monsterLevelDamage),
        new HiddenAttackerPercent(),
        new PinpointPercent(),
        new ComboPercent(),
        new FlatDamage(),
    ];
}
