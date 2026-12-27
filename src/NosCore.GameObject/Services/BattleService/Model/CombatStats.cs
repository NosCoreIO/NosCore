//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService.Model;

// Snapshot of combat-relevant stats resolved for a single hit. Pulling these into a
// flat struct lets the damage calculator stay pure and easy to test.
//
// Characters and monsters share this shape so the damage formula can use these fields
// directly without introspecting the underlying entity.
public readonly record struct CombatStats(
    int Level,
    CharacterClassType Class,
    int Morale,
    // Melee profile
    int MinHit,
    int MaxHit,
    int HitRate,
    int CriticalChance,
    int CriticalRate,
    int MeleeUpgrade,
    // Ranged profile
    int MinDistance,
    int MaxDistance,
    int DistanceRate,
    int DistanceCriticalChance,
    int DistanceCriticalRate,
    int RangedUpgrade,
    // Element
    byte Element,
    int ElementRate,
    int ElementRateSp,
    // Defence
    int Defence,
    int DistanceDefence,
    int MagicDefence,
    int DefenceDodge,
    int DistanceDefenceDodge,
    int DefenceUpgrade,
    // Resistances (per-element % reduction of incoming element damage)
    int FireResistance,
    int WaterResistance,
    int LightResistance,
    int DarkResistance,
    // Type 14: what the ATTACKER does to the defender's resistances. Carried by the attacker and
    // read against the defender's own, so a "reduces the enemy's fire resistance by 20" arrives
    // here as -20 and the damage step adds the two together.
    int EnemyFireResistance = 0,
    int EnemyWaterResistance = 0,
    int EnemyLightResistance = 0,
    int EnemyDarkResistance = 0,
    // Type 94: percentages of the resistance left once the attacker's reduction is counted.
    int FireResistancePercent = 0,
    int WaterResistancePercent = 0,
    int LightResistancePercent = 0,
    int DarkResistancePercent = 0,
    // Type 16: overrides of the ordinary dodge roll, both as a percentage.
    int GuaranteedHitChance = 0,
    int GuaranteedDodgeChance = 0,
    // Percentage added to the critical bonus of hits this entity takes; negative shrinks it.
    int CriticalDamageReceived = 0,
    // Percentage points added to the critical chance of whoever hits this entity.
    int CriticalReceivedChance = 0,
    // Percentages applied only when a player hits a player: more damage dealt, less taken.
    int PvpAttackPercent = 0,
    int PvpDefencePercent = 0,
    // Type 129 subtype 1: percent added to dodge against players.
    int PvpDodgePercent = 0,
    // Type 85 subtypes 4 and 5: percent added to hits on players of that faction.
    int AngelDamagePercent = 0,
    int DemonDamagePercent = 0,
    // Set on players only.
    FactionType Faction = FactionType.Neutral,
    // The worn weapons' own share of the attack above: an upgrade scales only this part.
    int WeaponMinHit = 0,
    int WeaponMaxHit = 0,
    int WeaponMinDistance = 0,
    int WeaponMaxDistance = 0,
    // The armour's own share of the defences above: an upgrade scales only this part.
    int ArmourDefence = 0,
    int ArmourDistanceDefence = 0,
    int ArmourMagicDefence = 0,
    bool IsPlayer = false,
    // Set on players only: wearing the specialist, whose skills carry its own element.
    bool IsTransformed = false,
    IReadOnlyList<ChanceDamage>? ChanceDamage = null,
    IReadOnlyList<ChanceDamageTaken>? ChanceDamageTaken = null,
    IReadOnlyList<ElementalDamageTaken>? ElementalDamageTaken = null,
    IReadOnlyList<LowUpgradeAttack>? LowUpgradeAttack = null,
    // Type 24 subtype 1: attack added to hits on one race.
    IReadOnlyList<RaceAttack>? RaceAttack = null,
    // Type 24 subtype 2: critical chance added to hits on one race.
    IReadOnlyList<RaceAttack>? RaceCritical = null,
    // Attack the skill in use adds to its own hit.
    AttackByKind SkillAttack = default,
    // Percent added to the whole attack before the target's defence.
    AttackByKind AttackPercent = default,
    // Set on monsters only, so that race bonuses never match a player.
    MonsterRace? Race = null,
    byte RaceType = 0,
    bool IsMapBoss = false,
    IReadOnlyList<RaceDamage>? RaceDamage = null,
    // Percentage added to hits on map bosses.
    int MapBossDamagePercent = 0,
    // Types 90 subtypes 21 and 41 and 127 subtype 41: percent added to hits on monsters released from a Sealed Vessel.
    bool IsSealedVesselMonster = false,
    int SealedVesselDamagePercent = 0,
    PvpShellStats PvpShell = default,
    // Magic hits read these rather than MinHit/MaxHit, which carry the melee bonuses.
    int? MinMagic = null,
    int? MaxMagic = null,
    // Type 84 subtype 3: percent chance that a hit calls an Onyx Dragon to strike again for half.
    int OnyxDragonChance = 0,
    // Type 81 subtype 2: percent chance of not being pushed, pulled or knocked back.
    int ForcedMovementResistance = 0,
    // Type 29 subtype 3: percent chance that a single-target hit also lands on everyone within
    // SurroundingDamageRadius cells of the target.
    int SurroundingDamageChance = 0,
    int SurroundingDamageRadius = 0,
    // Type 29 subtype 2: an attack that lands blows up and takes ExplosionDamage off each enemy within
    // ExplosionRadius cells of the attacker.
    int ExplosionRadius = 0,
    int ExplosionDamage = 0,
    // Type 43 subtype 4: damage added to each blow of an attack made from hiding.
    int AmbushDamage = 0,
    // Type 38 subtype 3: percent added to the final damage of this entity's critical hits.
    int FinalCriticalDamagePercent = 0,
    // Type 38 subtype 4: percent added to the final damage of critical hits this entity takes.
    int FinalCriticalDamageTakenPercent = 0,
    // Type 37 subtype 32: every hit that lands takes this percentage of the entity's maximum HP,
    // whatever its damage.
    int MaxHpPercentPerHit = 0,
    // Landed hits that kill this entity, each taking the same share of its maximum HP; 0 when it takes the damage dealt.
    int HitsToKill = 0,
    // Type 17 subtype 51: this entity's hits weigh the target's level only, not its morale bonuses.
    bool IgnoresEnemyMorale = false,
    // Type 2 subtype 5: every melee or ranged hit on this entity lands.
    bool CannotDodge = false,
    // Type 1 subtype 5: this entity's melee and ranged attacks never land; magic is untouched.
    bool PhysicalAttacksMiss = false,
    // Type 67 subtype 4: percent added to the damage this entity takes from follow-up skills.
    int ComboDamageTakenPercent = 0,
    // Type 16 subtype 31: this entity's ranged hits keep their full damage at close range.
    bool NoCloseRangePenalty = false,
    // Cells between this entity and the target of the hit being rolled; far unless the caller knows.
    int TargetDistance = int.MaxValue,
    // Type 62 subtype 21: percent added to this entity's hits for each cell between it and the target.
    int DamagePerCellPercent = 0,
    // Type 78 subtype 31: the chance that a basic attack strikes again, and the share of a normal
    // blow that second strike deals.
    int SecondBasicAttackChance = 0,
    int SecondBasicAttackPercent = 0,
    IReadOnlyList<DragonStrike>? DragonStrikes = null,
    HeroStrike? HeroStrike = null,
    // The cards this entity bears, for effects that count them.
    IReadOnlyCollection<BuffInstance>? Buffs = null,
    // Type 39 subtypes 11 and 12: this entity's HP stops at 1 rather than reaching 0, and its own
    // hits leave the target at 1 HP at least.
    bool CannotDie = false,
    // Types 57/41 and 62/11: blows land but take no HP.
    bool KeepsHp = false,
    // Type 36/21: the same, but a blow still shows its damage, as packet traces show on a sleeping Ginseng.
    bool HpLocked = false,
    bool AbsorbsBlows = false,
    bool CannotKill = false,
    // Type 53 subtype 41: the most one of this entity's hits can deal.
    int? DamageCap = null,
    // Type 6: the critical chance of this entity's hits, and of hits it takes, replaced outright;
    // 0 is "never" and outweighs the other side's override.
    int? CriticalChanceOverride = null,
    int? CriticalReceivedChanceOverride = null,
    // Type 93: percent added to the elemental damage of this entity's own element.
    int ElementPercent = 0,
    // Types 7 and 8: points added to the elemental share of a hit, of this entity's own element.
    int ElementalAttack = 0,
    // Type 42: this entity's hits carry no element.
    bool ElementNullified = false,
    // The three above for each element, since a monster's skill can have another element than the monster.
    ElementBoosts ElementBoosts = default,
    // Set on monsters and NPCs: unlike Race, a NosMate does not carry it. IsNpc tells the NPCs apart.
    bool IsMonster = false,
    bool IsNpc = false,
    // The kind of a monster's basic attack; null for whoever hits as hard with every kind.
    AttackKind? OwnAttackKind = null,
    // Set on pets and partners.
    bool IsMate = false,
    // Type 4 subtype 51 and type 96 subtype 3: percent added to hits on monsters.
    int MonsterDamagePercent = 0,
    // Types 34 and 35 subtype 5: percent added to the final damage this entity deals and takes.
    int DamageDealtPercent = 0,
    int DamageTakenPercent = 0,
    // Type 15: percent added to the physical part of the hits this entity takes, by the kind of attack.
    AttackByKind PhysicalDamageTakenPercent = default,
    // Types 10, 123 and 128 subtype 52: percent taken off hits from monsters of Acts 8 to 10.
    int MonsterDamageTakenReducedPercent = 0,
    // Type 84 subtype 1: each roll that lands ignores Percent of the target's defence.
    IReadOnlyList<ChanceDamage>? DefenceIgnoredChance = null,
    // Type 84 subtype 2: each roll that lands changes the critical damage this entity takes by Percent.
    IReadOnlyList<ChanceDamage>? CriticalDamageReceivedChance = null,
    bool IsHidden = false,
    // Type 88 subtype 2: damage added to each blow on a hidden target.
    int HiddenTargetDamage = 0,
    // Type 88 subtype 3: percent added to hits this entity takes from a hidden attacker.
    int HiddenAttackerDamageTakenPercent = 0,
    // Type 70 subtypes 4 and 5: damage and critical chance added to one skill of this entity.
    IReadOnlyList<SkillBonus>? SkillBonuses = null,
    IReadOnlyList<SkillBonus>? CriticalFromSkills = null,
    // Type 96 subtype 2: each roll that lands adds Percent points to the worn fairy's element for that hit.
    IReadOnlyList<ChanceDamage>? FairyElementChance = null,
    // Type 8 subtype 1: each roll that lands raises the attack of that hit, before the target's defence, by Percent.
    IReadOnlyList<ChanceDamage>? AttackPowerChance = null,
    // Share of its maximum HP this entity has left, read by type 132 subtype 1 on the attacker.
    int HpPercent = 100,
    IReadOnlyList<LowHpTargetDamage>? LowHpTargetDamage = null);

// Type 132 subtype 1: Percent added to hits on a target with less than HpPercent of its HP.
public readonly record struct LowHpTargetDamage(int HpPercent, int Percent);

public readonly record struct AttackByKind(int Melee, int Ranged, int Magical)
{
    public int Of(AttackKind kind) => kind switch
    {
        AttackKind.Ranged => Ranged,
        AttackKind.Magical => Magical,
        _ => Melee,
    };
}

public readonly record struct SkillBonus(short SkillVnum, int DamagePercent, int CriticalChance);

// A dragon that may join each blow and adds a share of the damage it dealt.
public readonly record struct DragonStrike(int Chance, int Percent);

// The hero the card CardId may call up once per skill, to add a share of the damage the skill dealt.
public readonly record struct HeroStrike(int Chance, int Percent, short CardId);

// Types 5 and 86: each hit that meets Scope rolls Chance percent to change its damage by Percent.
public readonly record struct ChanceDamage(int Chance, int Percent, ChanceDamageScope Scope = ChanceDamageScope.AnyHit);

public enum ChanceDamageScope
{
    AnyHit,
    MonsterOfSameOrHigherLevel,
    MonsterOfHigherLevel,
}

// Types 11 and 114: each hit taken of the given kind, or of any kind when Kind is null, and of the
// given element when Element is set, rolls Chance percent to change its damage by Percent.
public readonly record struct ChanceDamageTaken(int Chance, int Percent, AttackKind? Kind, byte? Element = null);

// Types 90 and 98: each hit taken of the given element, or of any when Element is null, rolls Chance percent to change
// its elemental share by Percent.
public readonly record struct ElementalDamageTaken(int Chance, int Percent, byte? Element = null);

// Type 12: an attack upgraded no further than the bearer's armour plus UpgradeMargin is Percent stronger or weaker.
public readonly record struct LowUpgradeAttack(int UpgradeMargin, int Percent, AttackKind? Kind = null);

// The card names the race as Race * 10 + RaceType.
public readonly record struct RaceAttack(MonsterRace Race, byte RaceType, int Value)
{
    public static RaceAttack FromCard(int race, int value) => new((MonsterRace)(race / 10), (byte)(race % 10), value);

    public bool Matches(MonsterRace race, byte raceType) => Race == race && RaceType == raceType;
}

// Percent added to hits on monsters of a race, or of one subtype of it when RaceType is set.
public readonly record struct RaceDamage(MonsterRace Race, byte? RaceType, int Percent)
{
    public bool Matches(MonsterRace race, byte raceType) =>
        Race == race && (RaceType == null || RaceType == raceType);

    // Type 71 subtype 1 names the race as Race * 10 + RaceType; type 50 subtype 4 names the high-level dragon.
    // Types 99 and 100 name one subtype each: low-level plants, animals and monsters, Kovolts and Catsies, the angel,
    // the demon among the people, and the low-level undead and spirit.
    public static RaceDamage? FromBCard(BCardDto card) => card.Effect() switch
    {
        BCardEffect.IncreaseDamageToLowLevelPlant => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Plant, card.FirstData),
        BCardEffect.DecreaseDamageToLowLevelPlant => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Plant, -card.FirstData),
        BCardEffect.IncreaseDamageToLowLevelAnimal => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Animal, card.FirstData),
        BCardEffect.DecreaseDamageToLowLevelAnimal => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Animal, -card.FirstData),
        BCardEffect.IncreaseDamageToLowLevelMonster => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Monster, card.FirstData),
        BCardEffect.DecreaseDamageToLowLevelMonster => new(MonsterRace.LowLevel, (byte)MonsterRaceType.Monster, -card.FirstData),
        BCardEffect.IncreaseDamageToKovolt => new(MonsterRace.Furry, (byte)FurryRaceType.Kovolt, card.FirstData),
        BCardEffect.DecreaseDamageToKovolt => new(MonsterRace.Furry, (byte)FurryRaceType.Kovolt, -card.FirstData),
        BCardEffect.IncreaseDamageToCatsie => new(MonsterRace.Furry, (byte)FurryRaceType.Catsy, card.FirstData),
        BCardEffect.DecreaseDamageToCatsie => new(MonsterRace.Furry, (byte)FurryRaceType.Catsy, -card.FirstData),
        BCardEffect.IncreaseDamageToLowLevelSpirit => new(MonsterRace.Spirit, 0, card.FirstData),
        BCardEffect.DecreaseDamageToLowLevelSpirit => new(MonsterRace.Spirit, 0, -card.FirstData),
        BCardEffect.IncreaseDamageToAngel => new(MonsterRace.Celestial, 0, card.FirstData),
        BCardEffect.DecreaseDamageToAngel => new(MonsterRace.Celestial, 0, -card.FirstData),
        BCardEffect.IncreaseDamageToDemon => new(MonsterRace.People, 3, card.FirstData),
        BCardEffect.DecreaseDamageToDemon => new(MonsterRace.People, 3, -card.FirstData),
        BCardEffect.IncreaseDamageToLowLevelUndead => new(MonsterRace.Undead, 0, card.FirstData),
        BCardEffect.DecreaseDamageToLowLevelUndead => new(MonsterRace.Undead, 0, -card.FirstData),
        BCardEffect.LeonaPassiveSkillIncreaseDamageAgainst =>
            new((MonsterRace)(card.FirstData / 10), (byte)(card.FirstData % 10), card.SecondData),
        BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased => new(MonsterRace.HighLevel, (byte)MonsterRaceType.Dragon, card.FirstData),
        _ => null,
    };
}

public enum AttackKind
{
    Melee,
    Ranged,
    Magical,
}
