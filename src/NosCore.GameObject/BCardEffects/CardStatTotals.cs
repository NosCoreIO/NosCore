//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.BCardEffects;

// The sums every carried card line adds to, folded into CombatStats once all lines are in.
public sealed class CardStatTotals
{
    public int AttackAll, AttackMelee, AttackRanged, AttackMagical;
    public int DamageAll, DamageMelee, DamageRanged, DamageMagical;
    public int CritInflicting, CritDamage, CritReceived, CritReceivedChance;
    public int DefenceAll, DefenceMelee, DefenceRanged, DefenceMagical;
    public int FactorAttackAll, FactorAttackMelee, FactorAttackRanged, FactorAttackMagical;
    public int FactorDefenceAll, FactorDefenceMelee, FactorDefenceRanged, FactorDefenceMagical;
    public int HitRate, HitRateMelee, HitRateRanged, HitRatePercent, Concentration, ConcentrationPercent, Dodge, DodgeMelee, DodgeRanged, DodgePercent, Morale;
    public int AttackLevel, DefenceLevel;
    public bool DefenceNullified, MeleeDefenceNullified, RangedDefenceNullified, MagicDefenceNullified;
    public bool CannotDodge, PhysicalAttacksMiss, DefenceLevelNullified, CannotDie, CannotKill, KeepsHp, HpLocked, AbsorbsBlows, Hidden;
    public int NoCloseRangePenalty;
    public int HiddenTargetDamage, HiddenAttackerDamageTaken;
    public int MoraleLocked, IgnoresEnemyMorale;
    public int? CritInflictedOverride, CritReceivedOverride, DamageCap;
    public int PvpAttack, PvpDefence, PvpDodge, AngelDamage, DemonDamage;
    public int DamageDealt, DamageTaken, ComboDamageTaken, AttackByMagicDefence;
    public int PhysicalTakenAll, PhysicalTakenMelee, PhysicalTakenRanged, PhysicalTakenMagical;
    public int FoeAll, FoeFire, FoeWater, FoeLight, FoeDark;
    public int ResistAll, ResistFire, ResistWater, ResistLight, ResistDark;
    public int ResistAllPercent, ResistFirePercent, ResistWaterPercent, ResistLightPercent, ResistDarkPercent;
    public int ElementAll, ElementFire, ElementWater, ElementLight, ElementDark;
    public int ElementPercentAll, ElementPercentFire, ElementPercentWater, ElementPercentLight, ElementPercentDark;
    public bool ShadowNullified;
    public int MonsterDamage, MonsterDamageTakenReduced, SealedVesselDamage;
    public int FairyElement, DamagePerCell, SecondBasicAttackChance, SecondBasicAttackPercent;
    public int HeroChance, HeroChanceIncrease, HeroDamagePercent, HeroAttackPercent;
    public int GuaranteedHit, GuaranteedDodge, DodgeByMissingHp;
    public int OnyxDragon, ForcedMovementResistance, SurroundingChance, SurroundingRadius, ExplosionRadius, ExplosionDamage, Ambush;
    public int FinalCrit, FinalCritTaken;
    public int DefencePercent, DefenceMeleePercent, DefenceRangedPercent, DefenceMagicPercent, MaxHpPercentPerHit;
    public List<DragonStrike>? DragonStrikes;
    public short HeroCardId;
    public List<ChanceDamage>? ChanceDamage;
    public List<ChanceDamage>? AttackPowerChance;
    public List<ChanceDamageTaken>? ChanceDamageTaken;
    public List<ElementalDamageTaken>? ElementalDamageTaken;
    public List<LowUpgradeAttack>? LowUpgradeAttack;
    public List<ChanceDamage>? DefenceIgnoredChance;
    public List<ChanceDamage>? FairyElementChance;
    public List<ChanceDamage>? CriticalDamageReceivedChance;
    public List<RaceAttack>? RaceAttack;
    public List<RaceAttack>? RaceCritical;
    public List<RaceDamage>? RaceDamage;
    public List<SkillBonus>? SkillBonuses;
    public List<SkillBonus>? CriticalFromSkills;
    public List<LowHpTargetDamage>? LowHpTargetDamage;

    // A hit carries one element, so lines for the others add nothing.
    public int ElementalAttack(byte element) => ElementAll + element switch
    {
        1 => ElementFire,
        2 => ElementWater,
        3 => ElementLight,
        4 => ElementDark,
        _ => 0,
    };

    public int ElementPercent(byte element) => ElementPercentAll + element switch
    {
        1 => ElementPercentFire,
        2 => ElementPercentWater,
        3 => ElementPercentLight,
        4 => ElementPercentDark,
        _ => 0,
    };

    public bool IsNullified(byte element) => ShadowNullified && element == (byte)ElementType.Dark;

    public ElementBoosts ElementBoosts() => new(BoostOf(1), BoostOf(2), BoostOf(3), BoostOf(4));

    private ElementBoost BoostOf(byte element) => new(ElementalAttack(element), ElementPercent(element), IsNullified(element));
}
