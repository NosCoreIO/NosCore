//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.CloseDefenceService;
using NosCore.Algorithm.DamageService;
using NosCore.Algorithm.DistanceDefenceService;
using NosCore.Algorithm.DistanceDodgeService;
using NosCore.Algorithm.HitDodgeService;
using NosCore.Algorithm.HitRateService;
using NosCore.Algorithm.MagicDefenceService;
using NosCore.Algorithm.SecondaryDamageService;
using NosCore.Algorithm.SecondaryHitRateService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Map;
using NosCore.Shared.Enumerations;
using NosCore.Packets.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Services.BattleService;

// Builds CombatStats from the underlying ECS components. Players synthesise their
// "base" profile from level+class, then add the worn
// equipment and fold in every active effect. Monsters read straight from NpcMonsterDto.
public sealed class BattleStatsProvider(
    IBuffService buffService,
    EquipmentService.IEquipmentStatsService equipmentStatsService,
    IDamageService damageService,
    ISecondaryDamageService secondaryDamageService,
    IHitRateService hitRateService,
    ISecondaryHitRateService secondaryHitRateService,
    ICloseDefenceService closeDefenceService,
    IDistanceDefenceService distanceDefenceService,
    IMagicDefenceService magicDefenceService,
    IHitDodgeService hitDodgeService,
    IDistanceDodgeService distanceDodgeService,
    SkillService.IPassiveSkillService passiveSkillService,
    INpcCombatCatalog npcCombatCatalog,
    ISessionRegistry sessionRegistry) : IBattleStatsProvider
{
    public CombatStats GetStats(IAliveEntity entity)
    {
        var gear = entity switch
        {
            PlayerComponentBundle => equipmentStatsService.Resolve(entity),
            MateComponentBundle { Mate.MateType: MateType.Partner } partner when partner.Owner(sessionRegistry) is { } owner
                => partner.Mate.GearStats(owner.Inventory),
            _ => EquipmentService.EquipmentStats.None,
        };

        // Flat equipment first: a card that raises attack by a percentage has to see the weapon.
        var withGear = ApplyEquipment(ResolveBaseStats(entity), gear);
        if (entity is MateComponentBundle && gear.Element != ElementType.Neutral)
        {
            // A transformed partner attacks with its card's element, not its own.
            withGear = withGear with { Element = (byte)gear.Element };
        }

        var passives = entity switch
        {
            PlayerComponentBundle character => passiveSkillService.GetBCards(character),
            MateComponentBundle mate => [.. mate.FamilyBonusBCards(sessionRegistry), .. OwnerGearBCards(mate)],
            INonPlayableEntity { NpcMonster: { } monster } and not MateComponentBundle => MonsterPassives(monster.NpcMonsterVNum),
            _ => Array.Empty<BCardDto>(),
        };

        return ApplyCards(withGear, buffService.GetActiveBuffs(entity), gear, passives, entity);
    }

    // What the owner wears to strengthen their NosMates' attack.
    private IEnumerable<BCardDto> OwnerGearBCards(MateComponentBundle mate) =>
        mate.Owner(sessionRegistry) is not { } owner
            ? []
            : (equipmentStatsService.Resolve(owner).BCards ?? [])
                .Where(c => c.Effect() == BCardEffect.MateAttackIncreased)
                .Select(c => new BCardDto
                {
                    Type = BCardEffect.ItemAttackIncreased.Type(), SubType = BCardEffect.ItemAttackIncreased.SubType(), FirstData = c.FirstData
                });

    // A monster's BASIC cards are always on; its CARD ones fire on triggers such as its death.
    private IReadOnlyList<BCardDto> MonsterPassives(short vnum) =>
        npcCombatCatalog.GetNpcBCards(vnum).Where(card => card.Slot == 0).ToArray();

    // Adds what the worn pieces carry.
    //
    // Nothing was doing this. CombatComponent is created all zeros in MapWorld and never written
    // to, so ReadCombat below always came back empty and a character fought on the level+class
    // base tables alone - in full gear exactly as naked. It raises nothing, because those tables
    // give plausible numbers: the only way to see it is to compare two characters.
    private static CombatStats ApplyEquipment(CombatStats stats, EquipmentService.EquipmentStats gear) =>
        stats with
        {
            MinHit = stats.MinHit + gear.MinHit,
            MaxHit = stats.MaxHit + gear.MaxHit,
            WeaponMinHit = gear.MinHit,
            WeaponMaxHit = gear.MaxHit,
            HitRate = stats.HitRate + gear.HitRate,
            CriticalChance = stats.CriticalChance + gear.CriticalChance,
            CriticalRate = stats.CriticalRate + gear.CriticalRate,
            MeleeUpgrade = stats.MeleeUpgrade + gear.MainWeaponUpgrade,
            MinDistance = stats.MinDistance + gear.MinDistance,
            MaxDistance = stats.MaxDistance + gear.MaxDistance,
            WeaponMinDistance = gear.MinDistance,
            WeaponMaxDistance = gear.MaxDistance,
            DistanceRate = stats.DistanceRate + gear.DistanceRate,
            DistanceCriticalChance = stats.DistanceCriticalChance + gear.DistanceCriticalChance,
            DistanceCriticalRate = stats.DistanceCriticalRate + gear.DistanceCriticalRate,
            RangedUpgrade = stats.RangedUpgrade + gear.SecondaryWeaponUpgrade,
            Defence = stats.Defence + gear.CloseDefence,
            DistanceDefence = stats.DistanceDefence + gear.DistanceDefence,
            MagicDefence = stats.MagicDefence + gear.MagicDefence,
            DefenceDodge = stats.DefenceDodge + gear.DefenceDodge,
            DistanceDefenceDodge = stats.DistanceDefenceDodge + gear.DistanceDefenceDodge,
            DefenceUpgrade = stats.DefenceUpgrade + gear.ArmourUpgrade,
            Element = stats.Element != 0 ? stats.Element : (byte)gear.Element,
            ElementRate = stats.ElementRate + gear.ElementRate,
            ElementRateSp = stats.ElementRateSp + gear.SpecialistElementRate,
            FireResistance = stats.FireResistance + gear.FireResistance,
            WaterResistance = stats.WaterResistance + gear.WaterResistance,
            LightResistance = stats.LightResistance + gear.LightResistance,
            DarkResistance = stats.DarkResistance + gear.DarkResistance,
            RaceDamage = gear.RaceDamage,
            MapBossDamagePercent = gear.MapBossDamagePercent,
            PvpShell = gear.PvpShell,
        };

    private CombatStats ResolveBaseStats(IAliveEntity entity) => entity switch
    {
        MateComponentBundle mate => FromMate(mate.Mate, entity.Level, entity.HeroLevel),
        MonsterComponentBundle monster => FromMonster(monster.NpcMonster, entity.Level, entity.HeroLevel) with
        {
            IsSealedVesselMonster = monster.World.HasComponent<SealedVesselComponent>(monster.Entity),
            HitsToKill = monster.NpcMonster.HitsToKill,
            // None of the 270 or so blows of planted bombs and mines in the packet traces misses.
            GuaranteedHitChance = monster.Summon() is { FightsForPlayers: true } ? 100 : 0,
        },
        INonPlayableEntity npc => FromMonster(npc.NpcMonster, entity.Level, entity.HeroLevel),
        PlayerComponentBundle character => FromCharacter(character),
        _ => default,
    };

    private static CombatStats FromMonster(NpcMonsterDto mob, byte level, byte heroLevel) => new(
        Level: level,
        HeroLevel: heroLevel,
        Class: CharacterClassType.Adventurer, // monsters use skill.Type directly; class is unused for mobs
        Morale: level,
        MinHit: mob.DamageMinimum,
        MaxHit: mob.DamageMaximum,
        HitRate: mob.Concentrate,
        CriticalChance: mob.CriticalChance,
        CriticalRate: mob.CriticalRate,
        MeleeUpgrade: mob.AttackUpgrade,
        MinDistance: mob.DamageMinimum,
        MaxDistance: mob.DamageMaximum,
        DistanceRate: mob.Concentrate,
        DistanceCriticalChance: mob.CriticalChance,
        DistanceCriticalRate: mob.CriticalRate,
        RangedUpgrade: mob.AttackUpgrade,
        Element: mob.Element,
        ElementRate: mob.ElementRate,
        ElementRateSp: 0,
        Defence: mob.CloseDefence,
        DefenceRate: mob.DefenceDodge,
        DistanceDefence: mob.DistanceDefence,
        DistanceDefenceRate: mob.DistanceDefenceDodge,
        MagicDefence: mob.MagicDefence,
        DefenceDodge: mob.DefenceDodge,
        DistanceDefenceDodge: mob.DistanceDefenceDodge,
        DefenceUpgrade: mob.DefenceUpgrade,
        FireResistance: mob.FireResistance,
        WaterResistance: mob.WaterResistance,
        LightResistance: mob.LightResistance,
        DarkResistance: mob.DarkResistance,
        Race: (MonsterRace)mob.Race,
        RaceType: mob.RaceType,
        IsMapBoss: mob.MonsterType == MonsterType.Boss,
        IsMonster: true);

    private static CombatStats FromMate(MateService.Mate mate, byte level, byte heroLevel)
    {
        var stats = FromMonster(mate.NpcMonster, level, heroLevel) with
        {
            IsMonster = false,
            MinHit = mate.DamageMinimum,
            MaxHit = mate.DamageMaximum,
            HitRate = mate.Concentrate,
            MinDistance = mate.DamageMinimum,
            MaxDistance = mate.DamageMaximum,
            DistanceRate = mate.Concentrate,
            Defence = mate.CloseDefence,
            DefenceRate = mate.Dodge,
            DistanceDefence = mate.DistanceDefence,
            DistanceDefenceRate = mate.Dodge,
            MagicDefence = mate.MagicDefence,
            DefenceDodge = mate.Dodge,
            DistanceDefenceDodge = mate.Dodge,
        };

        // A pet's upgrades are the attack and defence levels it trained up to.
        return mate.MateType == MateType.Pet
            ? stats with { MeleeUpgrade = mate.Attack, RangedUpgrade = mate.Attack, DefenceUpgrade = mate.Defence }
            : stats;
    }

    private CombatStats FromCharacter(PlayerComponentBundle character)
    {
        var level = character.Level;
        var cls = character.Class;
        var combat = ReadCombat(character);

        // The main weapon's slot carries the class table; for an archer that is the bow.
        var baseMinHit = (int)damageService.GetMinDamage(cls, level);
        var baseMinDistance = (int)secondaryDamageService.GetSecondaryMinDamage(cls, level);
        var baseMaxHit = (int)damageService.GetMaxDamage(cls, level);
        var baseMaxDistance = (int)secondaryDamageService.GetSecondaryMaxDamage(cls, level);
        var baseHitRate = (int)hitRateService.GetHitRate(cls, level);
        var baseDistanceRate = (int)secondaryHitRateService.GetSecondaryHitRate(cls, level);
        var baseDefence = (int)closeDefenceService.GetCloseDefence(cls, level);
        var baseDistanceDefence = (int)distanceDefenceService.GetDistanceDefence(cls, level);
        var baseMagicDefence = (int)magicDefenceService.GetMagicDefence(cls, level);
        var baseDodge = (int)hitDodgeService.GetHitDodge(cls, level);
        var baseDistanceDodge = (int)distanceDodgeService.GetDistanceDodge(cls, level);

        return new CombatStats(
            Level: level,
            HeroLevel: character.HeroLevel,
            Class: cls,
            IsPlayer: true,
            IsTransformed: character.UseSp,
            Faction: character.Faction,
            Morale: level, // morale is Level + MoraleUp buffs; buffs added later
            MinHit: Math.Max(baseMinHit, combat.MinHit),
            MaxHit: Math.Max(baseMaxHit, combat.MaxHit),
            HitRate: combat.HitRate > 0 ? combat.HitRate : baseHitRate,
            CriticalChance: combat.CriticalChance,
            CriticalRate: combat.CriticalRate,
            MeleeUpgrade: 0,
            MinDistance: Math.Max(baseMinDistance, combat.MinDistance),
            MaxDistance: Math.Max(baseMaxDistance, combat.MaxDistance),
            DistanceRate: combat.DistanceRate > 0 ? combat.DistanceRate : baseDistanceRate,
            DistanceCriticalChance: combat.DistanceCriticalChance,
            DistanceCriticalRate: combat.DistanceCriticalRate,
            RangedUpgrade: 0,
            Element: (byte)combat.Element,
            ElementRate: combat.ElementRate,
            ElementRateSp: 0,
            Defence: combat.Defence > 0 ? combat.Defence : baseDefence,
            DefenceRate: combat.DefenceRate,
            DistanceDefence: combat.DistanceDefence > 0 ? combat.DistanceDefence : baseDistanceDefence,
            DistanceDefenceRate: combat.DistanceDefenceRate,
            MagicDefence: combat.MagicDefence > 0 ? combat.MagicDefence : baseMagicDefence,
            DefenceDodge: combat.DefenceRate > 0 ? combat.DefenceRate : baseDodge,
            DistanceDefenceDodge: combat.DistanceDefenceRate > 0 ? combat.DistanceDefenceRate : baseDistanceDodge,
            DefenceUpgrade: 0,
            FireResistance: combat.FireResistance,
            WaterResistance: combat.WaterResistance,
            LightResistance: combat.LightResistance,
            DarkResistance: combat.DarkResistance);
    }

    private static CombatComponent ReadCombat(IAliveEntity entity)
    {
        if (entity is PlayerComponentBundle player)
        {
            var (playerEntity, world) = player.At;
            var comp = world.TryGetComponent<CombatComponent>(playerEntity);
            if (comp.HasValue) return comp.Value;
        }
        return default;
    }

    // Each carried line goes to the effect class that claims it, which adds to the totals; the totals
    // are then folded into CombatStats. A line no class claims adds nothing, so content can ship it
    // ahead of server-side handling.
    private static CombatStats ApplyCards(CombatStats stats, IReadOnlyCollection<BuffInstance> buffs,
        EquipmentService.EquipmentStats gear, IReadOnlyList<BCardDto> passives, IAliveEntity target)
    {
        var equipment = gear.BCards;
        stats = stats with { Buffs = buffs, HpPercent = target.MaxHp <= 0 ? 100 : (int)((long)target.Hp * 100 / target.MaxHp) };
        if (buffs.Count == 0 && equipment.Count == 0 && passives.Count == 0) return stats;

        var totals = new CardStatTotals();
        var level = target.Level;

        // Worn pieces fold in the same pass as the buffs: two passes would apply each percentage to a
        // different base.
        foreach (var buff in buffs)
        {
            foreach (var card in buff.BCards)
            {
                BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, target, level, buffs, buff));
            }
        }

        foreach (var card in equipment)
        {
            BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, target, level, buffs));
        }

        foreach (var card in passives)
        {
            BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, target, level, buffs));
        }

        var elementPercent = totals.ElementPercentAll + stats.Element switch
        {
            1 => totals.ElementPercentFire,
            2 => totals.ElementPercentWater,
            3 => totals.ElementPercentLight,
            4 => totals.ElementPercentDark,
            _ => 0,
        };

        var folded = stats with
        {
            Morale = stats.Morale + (totals.MoraleLocked > 0 ? 0 : totals.Morale),
            IgnoresEnemyMorale = stats.IgnoresEnemyMorale || totals.IgnoresEnemyMorale > 0,
            MeleeUpgrade = stats.MeleeUpgrade + totals.AttackLevel,
            RangedUpgrade = stats.RangedUpgrade + totals.AttackLevel,
            DefenceUpgrade = stats.DefenceUpgrade + totals.DefenceLevel,
            MinHit = ByFactor((int)((stats.MinHit + totals.AttackAll + totals.AttackMelee) * (1 + (totals.DamageAll + totals.DamageMelee) / 100.0)), totals.FactorAttackAll + totals.FactorAttackMelee),
            MaxHit = ByFactor((int)((stats.MaxHit + totals.AttackAll + totals.AttackMelee) * (1 + (totals.DamageAll + totals.DamageMelee) / 100.0)), totals.FactorAttackAll + totals.FactorAttackMelee),
            MinDistance = ByFactor((int)((stats.MinDistance + totals.AttackAll + totals.AttackRanged) * (1 + (totals.DamageAll + totals.DamageRanged) / 100.0)), totals.FactorAttackAll + totals.FactorAttackRanged),
            MaxDistance = ByFactor((int)((stats.MaxDistance + totals.AttackAll + totals.AttackRanged) * (1 + (totals.DamageAll + totals.DamageRanged) / 100.0)), totals.FactorAttackAll + totals.FactorAttackRanged),
            MinMagic = ByFactor((int)(((stats.MinMagic ?? stats.MinHit) + totals.AttackAll + totals.AttackMagical) * (1 + (totals.DamageAll + totals.DamageMagical) / 100.0)), totals.FactorAttackAll + totals.FactorAttackMagical),
            MaxMagic = ByFactor((int)(((stats.MaxMagic ?? stats.MaxHit) + totals.AttackAll + totals.AttackMagical) * (1 + (totals.DamageAll + totals.DamageMagical) / 100.0)), totals.FactorAttackAll + totals.FactorAttackMagical),
            EnemyFireResistance = stats.EnemyFireResistance + totals.FoeAll + totals.FoeFire,
            EnemyWaterResistance = stats.EnemyWaterResistance + totals.FoeAll + totals.FoeWater,
            EnemyLightResistance = stats.EnemyLightResistance + totals.FoeAll + totals.FoeLight,
            EnemyDarkResistance = stats.EnemyDarkResistance + totals.FoeAll + totals.FoeDark,
            HitRate = ByPercent(stats.HitRate + totals.HitRate + totals.HitRateMelee, totals.HitRatePercent),
            DistanceRate = ByPercent(stats.DistanceRate + totals.HitRate + totals.HitRateRanged, totals.HitRatePercent),
            CriticalChance = stats.CriticalChance + totals.CritInflicting,
            CriticalRate = stats.CriticalRate + totals.CritDamage,
            DistanceCriticalChance = stats.DistanceCriticalChance + totals.CritInflicting,
            DistanceCriticalRate = stats.DistanceCriticalRate + totals.CritDamage,
            Defence = totals.DefenceNullified || totals.MeleeDefenceNullified ? 0 : ByPercent(ByFactor(stats.Defence + totals.DefenceAll + totals.DefenceMelee, totals.FactorDefenceAll + totals.FactorDefenceMelee), totals.DefencePercent + totals.DefenceMeleePercent),
            DistanceDefence = totals.DefenceNullified || totals.RangedDefenceNullified ? 0 : ByPercent(ByFactor(stats.DistanceDefence + totals.DefenceAll + totals.DefenceRanged, totals.FactorDefenceAll + totals.FactorDefenceRanged), totals.DefencePercent + totals.DefenceRangedPercent),
            MagicDefence = totals.DefenceNullified || totals.MagicDefenceNullified ? 0 : ByPercent(ByFactor(stats.MagicDefence + totals.DefenceAll + totals.DefenceMagical, totals.FactorDefenceAll + totals.FactorDefenceMagical), totals.DefencePercent + totals.DefenceMagicPercent),
            DefenceDodge = ByPercent(stats.DefenceDodge + totals.Dodge + totals.DodgeMelee, totals.DodgePercent),
            DistanceDefenceDodge = ByPercent(stats.DistanceDefenceDodge + totals.Dodge + totals.DodgeRanged, totals.DodgePercent),
            // "All" adds to each of the four rather than living in a fifth field: the
            // damage step reads one resistance, picked by the attacker's element, and a
            // separate total would have to be remembered at every one of those reads.
            FireResistance = stats.FireResistance + totals.ResistAll + totals.ResistFire,
            WaterResistance = stats.WaterResistance + totals.ResistAll + totals.ResistWater,
            LightResistance = stats.LightResistance + totals.ResistAll + totals.ResistLight,
            DarkResistance = stats.DarkResistance + totals.ResistAll + totals.ResistDark,
            ElementRate = stats.ElementRate + (gear.FairyWorn ? totals.FairyElement : 0),
            ElementalAttack = stats.ElementalAttack + totals.ElementalAttack(stats.Element),
            GuaranteedHitChance = stats.GuaranteedHitChance + totals.GuaranteedHit,
            OnyxDragonChance = stats.OnyxDragonChance + totals.OnyxDragon,
            ForcedMovementResistance = stats.ForcedMovementResistance + totals.ForcedMovementResistance,
            SurroundingDamageChance = stats.SurroundingDamageChance + totals.SurroundingChance,
            SurroundingDamageRadius = Math.Max(stats.SurroundingDamageRadius, totals.SurroundingRadius),
            ExplosionRadius = Math.Max(stats.ExplosionRadius, totals.ExplosionRadius),
            ExplosionDamage = stats.ExplosionDamage + totals.ExplosionDamage,
            AmbushDamage = stats.AmbushDamage + totals.Ambush,
            SecondBasicAttackChance = stats.SecondBasicAttackChance + totals.SecondBasicAttackChance,
            SecondBasicAttackPercent = Math.Max(stats.SecondBasicAttackPercent, totals.SecondBasicAttackPercent),
            SummonedStrikes = SummonedStrikes(totals),
            DamagePerCellPercent = stats.DamagePerCellPercent + totals.DamagePerCell,
            FinalCriticalDamagePercent = stats.FinalCriticalDamagePercent + totals.FinalCrit,
            FinalCriticalDamageTakenPercent = stats.FinalCriticalDamageTakenPercent + totals.FinalCritTaken,
            MaxHpPercentPerHit = stats.MaxHpPercentPerHit + totals.MaxHpPercentPerHit,
            CannotDodge = stats.CannotDodge || totals.CannotDodge,
            NoCloseRangePenalty = stats.NoCloseRangePenalty || totals.NoCloseRangePenalty > 0,
            CannotDie = stats.CannotDie || totals.CannotDie,
            KeepsHp = stats.KeepsHp || totals.KeepsHp,
            CannotKill = stats.CannotKill || totals.CannotKill,
            DamageCap = totals.DamageCap ?? stats.DamageCap,
            CriticalChanceOverride = totals.CritInflictedOverride ?? stats.CriticalChanceOverride,
            CriticalReceivedChanceOverride = totals.CritReceivedOverride ?? stats.CriticalReceivedChanceOverride,
            GuaranteedDodgeChance = stats.GuaranteedDodgeChance + totals.GuaranteedDodge
                + MissingHpPercent(target) * totals.DodgeByMissingHp / 100,
            CriticalDamageReceived = stats.CriticalDamageReceived + totals.CritReceived,
            CriticalReceivedChance = stats.CriticalReceivedChance + totals.CritReceivedChance,
            PvpAttackPercent = stats.PvpAttackPercent + totals.PvpAttack,
            PvpDefencePercent = stats.PvpDefencePercent + totals.PvpDefence,
            PvpDodgePercent = stats.PvpDodgePercent + totals.PvpDodge,
            AngelDamagePercent = stats.AngelDamagePercent + totals.AngelDamage,
            DemonDamagePercent = stats.DemonDamagePercent + totals.DemonDamage,
            ChanceDamage = totals.ChanceDamage ?? stats.ChanceDamage,
            AttackPowerChance = totals.AttackPowerChance ?? stats.AttackPowerChance,
            ChanceDamageTaken = totals.ChanceDamageTaken ?? stats.ChanceDamageTaken,
            LowLevelDamageTaken = totals.LowLevelDamageTaken ?? stats.LowLevelDamageTaken,
            RaceAttack = totals.RaceAttack ?? stats.RaceAttack,
            RaceDamage = totals.RaceDamage == null ? stats.RaceDamage : [.. stats.RaceDamage ?? [], .. totals.RaceDamage],
            ElementPercent = stats.ElementPercent + elementPercent,
            MonsterDamagePercent = stats.MonsterDamagePercent + totals.MonsterDamage,
            SealedVesselDamagePercent = stats.SealedVesselDamagePercent + totals.SealedVesselDamage,
            MonsterDamageTakenReducedPercent = stats.MonsterDamageTakenReducedPercent + totals.MonsterDamageTakenReduced,
            DefenceIgnoredChance = totals.DefenceIgnoredChance ?? stats.DefenceIgnoredChance,
            FairyElementChance = gear.FairyWorn ? totals.FairyElementChance ?? stats.FairyElementChance : null,
            DamageDealtPercent = stats.DamageDealtPercent + totals.DamageDealt,
            DamageTakenPercent = stats.DamageTakenPercent + totals.DamageTaken,
            CriticalDamageReceivedChance = totals.CriticalDamageReceivedChance ?? stats.CriticalDamageReceivedChance,
            IsHidden = stats.IsHidden || totals.Hidden,
            HiddenTargetDamage = stats.HiddenTargetDamage + totals.HiddenTargetDamage,
            HiddenAttackerDamageTakenPercent = stats.HiddenAttackerDamageTakenPercent + totals.HiddenAttackerDamageTaken,
            SkillBonuses = totals.SkillBonuses ?? stats.SkillBonuses,
            CriticalFromSkills = totals.CriticalFromSkills ?? stats.CriticalFromSkills,
            LowHpTargetDamage = totals.LowHpTargetDamage ?? stats.LowHpTargetDamage,
        };

        // Type 108 subtype 51: attack raised by a share of the magic defence the other cards leave.
        var fromDefence = folded.MagicDefence * totals.AttackByMagicDefence / 100;
        return fromDefence == 0 ? folded : folded with
        {
            MinHit = folded.MinHit + fromDefence,
            MaxHit = folded.MaxHit + fromDefence,
            MinDistance = folded.MinDistance + fromDefence,
            MaxDistance = folded.MaxDistance + fromDefence,
            MinMagic = folded.MinMagic + fromDefence,
            MaxMagic = folded.MaxMagic + fromDefence,
        };
    }

    private static List<SummonedStrike>? SummonedStrikes(CardStatTotals totals) => totals.HeroChance == 0
        ? totals.SummonedStrikes
        : [.. totals.SummonedStrikes ?? [], new SummonedStrike(totals.HeroChance + totals.HeroChanceIncrease,
            ByPercent(totals.HeroDamagePercent, totals.HeroAttackPercent), SkillsOnly: true)];

    // A whole factor, the way types 34 and 35 state it: the negative half divides rather
    // than subtracting, and zero is not a factor.
    private static int ByFactor(int value, int factor) => factor switch
    {
        > 0 => value * factor,
        < 0 => value / -factor,
        _ => value,
    };

    private static int ByPercent(int value, int percent) => value * (100 + percent) / 100;

    // Type 108 subtype 21: "(percent of HP missing * %s/100)%% probability of dodging attacks".
    private static int MissingHpPercent(IAliveEntity entity) =>
        entity.MaxHp <= 0 ? 0 : (int)((long)(entity.MaxHp - entity.Hp) * 100 / entity.MaxHp);

    // A skill's own critical cards count for its own hit, on top of what its caster carries.
    public static CombatStats WithSkillBonuses(CombatStats stats, SkillInfo skill)
    {
        var totals = new CardStatTotals { CritInflictedOverride = stats.CriticalChanceOverride };
        foreach (var card in skill.BCards.Concat(skill.ChargeBCards ?? []))
        {
            if (OwnHitEffects.Contains(card.Effect()))
            {
                BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, null, stats.Level, stats.Buffs ?? []));
            }
            else if (card.Effect() == BCardEffect.HideBarrelSkillDamageByDistanceIncreased)
            {
                totals.DamagePerCell += card.FirstData;
            }
        }

        foreach (var bonus in stats.SkillBonuses ?? [])
        {
            if (bonus.SkillVnum == skill.SkillVnum)
            {
                totals.CritInflicting += bonus.CriticalChance;
                totals.DamageDealt += bonus.DamagePercent;
            }
        }

        return stats with
        {
            DamageDealtPercent = stats.DamageDealtPercent + totals.DamageDealt,
            CriticalChance = stats.CriticalChance + totals.CritInflicting,
            DistanceCriticalChance = stats.DistanceCriticalChance + totals.CritInflicting,
            CriticalRate = stats.CriticalRate + totals.CritDamage,
            DistanceCriticalRate = stats.DistanceCriticalRate + totals.CritDamage,
            CriticalChanceOverride = totals.CritInflictedOverride,
            DamagePerCellPercent = stats.DamagePerCellPercent + totals.DamagePerCell,
            ElementalAttack = stats.ElementalAttack + totals.ElementalAttack(stats.Element),
        };
    }

    // The lines of a skill that only change the hit it deals.
    private static readonly FrozenSet<BCardEffect> OwnHitEffects = new[]
    {
        BCardEffect.CriticalInflictingIncreased,
        BCardEffect.CriticalInflictingReduced,
        BCardEffect.CriticalDamageIncreased,
        BCardEffect.CriticalDamageIncreasedInflictingReduced,
        BCardEffect.SpecialCriticalAlwaysInflict,
        BCardEffect.SpecialCriticalNeverInflict,
        BCardEffect.SpecialCriticalInflictingChancePercent,
        BCardEffect.ArmourPiercingCriticalDamageWhileActive,
        BCardEffect.ArmourPiercingCriticalDamageWhileActiveReduced,
        BCardEffect.ArmourPiercingCriticalChanceWhileActive,
        BCardEffect.ArmourPiercingCriticalChanceWhileActiveReduced,
        BCardEffect.ElementFireIncreased,
        BCardEffect.ElementFireDecreased,
        BCardEffect.ElementWaterIncreased,
        BCardEffect.ElementWaterDecreased,
        BCardEffect.ElementLightIncreased,
        BCardEffect.ElementLightDecreased,
        BCardEffect.ElementDarkIncreased,
        BCardEffect.ElementDarkDecreased,
        BCardEffect.ElementAllIncreased,
        BCardEffect.ElementAllDecreased,
        BCardEffect.IncreaseDamageFireIncreased,
        BCardEffect.IncreaseDamageFireDecreased,
        BCardEffect.IncreaseDamageWaterIncreased,
        BCardEffect.IncreaseDamageWaterDecreased,
        BCardEffect.IncreaseDamageLightIncreased,
        BCardEffect.IncreaseDamageLightDecreased,
        BCardEffect.IncreaseDamageDarkIncreased,
        BCardEffect.IncreaseDamageDarkDecreased,
    }.ToFrozenSet();

    public static int ScaleByLevel(BCardDto card, int level)
    {
        // IsLevelScaled + IsLevelDivided together means "first/level",
        // IsLevelScaled alone means "first * level". Default path uses FirstData as-is.
        if (!card.IsLevelScaled) return card.FirstData;
        if (card.IsLevelDivided) return card.FirstData == 0 ? 0 : Math.Max(1, level / Math.Max(1, card.FirstData));
        return card.FirstData * Math.Max(1, level);
    }

    public static int ScaleSecondByLevel(BCardDto card, int level) =>
        card.IsSecondLevelScaled ? card.SecondData * Math.Max(1, level) : card.SecondData;
}
