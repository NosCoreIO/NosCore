//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.AttributeService;
using NosCore.Algorithm.MateStatService;
using NosCore.Algorithm.PartnerStatService;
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
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService;

// Builds CombatStats from the underlying ECS components. Players synthesise their
// "base" profile from level+class, then add the worn
// equipment and fold in every active effect. Monsters read straight from NpcMonsterDto.
public sealed class BattleStatsProvider(
    IBuffService buffService,
    ILastingEffectService lastingEffects,
    IAttributeService attributeService,
    IPartnerStatService partnerStatService) : IBattleStatsProvider
{
    public CombatStats GetStats(IAliveEntity entity) => Resolve(entity, buffService.GetActiveBuffs(entity));

    public CombatStats GetSheet(PlayerComponentBundle player) => Resolve(player, []);

    private CombatStats Resolve(IAliveEntity entity, IReadOnlyCollection<BuffInstance> buffs)
    {
        var (gear, lasting) = lastingEffects.Of(entity);

        // Flat equipment first: a card that raises attack by a percentage has to see the weapon.
        var withGear = ApplyEquipment(ResolveBaseStats(entity), gear);
        if (entity is MateComponentBundle && gear.Element != ElementType.Neutral)
        {
            // A transformed partner attacks with its card's element, not its own.
            withGear = withGear with { Element = (byte)gear.Element };
        }

        return ApplyCards(withGear, buffs, gear, lasting, entity);
    }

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
            ArmourDefence = stats.ArmourDefence + gear.ArmourCloseDefence,
            ArmourDistanceDefence = stats.ArmourDistanceDefence + gear.ArmourDistanceDefence,
            ArmourMagicDefence = stats.ArmourMagicDefence + gear.ArmourMagicDefence,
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
        MateComponentBundle mate => FromMate(mate.Mate, entity.Level),
        MonsterComponentBundle monster => FromMonster(monster.NpcMonster, entity.Level) with
        {
            IsSealedVesselMonster = monster.World.HasComponent<SealedVesselComponent>(monster.Entity),
            HitsToKill = monster.NpcMonster.HitsToKill,
            // None of the thousands of blows of bombs, mines and partners' allies in the packet traces misses. A miniature,
            // which outlives its blow, misses one in ten like any monster.
            GuaranteedHitChance = monster.Summon() is { FightsForPlayers: true } && monster.NpcMonster.DisappearAfterHitting ? 100 : 0,
        },
        INonPlayableEntity npc => FromMonster(npc.NpcMonster, entity.Level) with { IsNpc = true },
        PlayerComponentBundle character => FromCharacter(character),
        _ => default,
    };

    private CombatStats FromMonster(NpcMonsterDto mob, byte level) => WithOwnArmour(new(
        Level: level,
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
        DistanceDefence: mob.DistanceDefence,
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
        IsMonster: true,
        OwnAttackKind: (AttackKind)mob.AttackClass), mob.Race, mob.Level, default);

    // A creature's own armour is what its defence holds above that of its race and level without any. A partner has
    // none of its own: it wears items.
    private CombatStats WithOwnArmour(CombatStats stats, byte race, byte level, MateGrowth growth) => stats with
    {
        ArmourDefence = Math.Max(0, stats.Defence - partnerStatService.GetCloseDefence(race, level, growth)),
        ArmourDistanceDefence = Math.Max(0, stats.DistanceDefence - partnerStatService.GetDistanceDefence(race, level, growth)),
        ArmourMagicDefence = Math.Max(0, stats.MagicDefence - partnerStatService.GetMagicDefence(race, level, growth)),
    };

    private CombatStats FromMate(MateService.Mate mate, byte level)
    {
        var kind = mate.NpcMonster;
        var stats = WithOwnArmour(FromMonster(kind, level) with
        {
            IsMonster = false,
            IsMate = true,
            OwnAttackKind = null,
            MinHit = mate.DamageMinimum,
            MaxHit = mate.DamageMaximum,
            HitRate = mate.Concentrate,
            CriticalChance = mate.CriticalChance,
            CriticalRate = mate.CriticalRate,
            DistanceCriticalChance = mate.CriticalChance,
            DistanceCriticalRate = mate.CriticalRate,
            MinDistance = mate.DamageMinimum,
            MaxDistance = mate.DamageMaximum,
            DistanceRate = mate.Concentrate,
            Defence = mate.CloseDefence,
            DistanceDefence = mate.DistanceDefence,
            MagicDefence = mate.MagicDefence,
            DefenceDodge = mate.Dodge,
            DistanceDefenceDodge = mate.Dodge,
        }, kind.Race, mate.Level, new MateGrowth((short)kind.PetInfoVal1, (short)kind.PetInfoVal2, (short)kind.PetInfoVal3));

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

        // The main weapon's slot carries the class's attack; for an archer that is the bow.
        var trained = attributeService.GetStats(cls, attributeService.GetAttributes(cls, level) + character.TrainedAttributes());

        return new CombatStats(
            Level: level,
            Class: cls,
            IsPlayer: true,
            IsTransformed: character.UseSp,
            Faction: character.Faction,
            Morale: level, // morale is Level + MoraleUp buffs; buffs added later
            MinHit: Math.Max(trained.Attack, combat.MinHit),
            MaxHit: Math.Max(trained.Attack, combat.MaxHit),
            HitRate: combat.HitRate > 0 ? combat.HitRate : trained.HitRate,
            CriticalChance: combat.CriticalChance,
            CriticalRate: combat.CriticalRate,
            MeleeUpgrade: 0,
            MinDistance: Math.Max(trained.SecondaryAttack, combat.MinDistance),
            MaxDistance: Math.Max(trained.SecondaryAttack, combat.MaxDistance),
            DistanceRate: combat.DistanceRate > 0 ? combat.DistanceRate : trained.SecondaryHitRate,
            DistanceCriticalChance: combat.DistanceCriticalChance,
            DistanceCriticalRate: combat.DistanceCriticalRate,
            RangedUpgrade: 0,
            Element: (byte)combat.Element,
            ElementRate: combat.ElementRate,
            ElementRateSp: 0,
            Defence: combat.Defence > 0 ? combat.Defence : trained.CloseDefence,
            DistanceDefence: combat.DistanceDefence > 0 ? combat.DistanceDefence : trained.DistanceDefence,
            MagicDefence: combat.MagicDefence > 0 ? combat.MagicDefence : trained.MagicDefence,
            DefenceDodge: combat.DefenceRate > 0 ? combat.DefenceRate : trained.CloseDodge,
            DistanceDefenceDodge: combat.DistanceDefenceRate > 0 ? combat.DistanceDefenceRate : trained.DistanceDodge,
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
        EquipmentService.EquipmentStats gear, IReadOnlyList<BCardDto> lasting, IAliveEntity target)
    {
        stats = stats with { Buffs = buffs, HpPercent = target.MaxHp <= 0 ? 100 : (int)((long)target.Hp * 100 / target.MaxHp) };
        if (buffs.Count == 0 && lasting.Count == 0) return stats;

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

        foreach (var card in lasting)
        {
            BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, target, level, buffs));
        }

        var (main, secondary) = WeaponKindsOf(stats);
        var folded = stats with
        {
            Morale = stats.Morale + (totals.MoraleLocked > 0 ? 0 : totals.Morale),
            IgnoresEnemyMorale = stats.IgnoresEnemyMorale || totals.IgnoresEnemyMorale > 0,
            MeleeUpgrade = stats.MeleeUpgrade + totals.AttackLevel,
            RangedUpgrade = stats.RangedUpgrade + totals.AttackLevel,
            DefenceUpgrade = totals.DefenceLevelNullified ? 0 : stats.DefenceUpgrade + totals.DefenceLevel,
            MinHit = Attack(totals, stats.MinHit, main),
            MaxHit = Attack(totals, stats.MaxHit, main),
            MinDistance = Attack(totals, stats.MinDistance, secondary),
            MaxDistance = Attack(totals, stats.MaxDistance, secondary),
            MinMagic = Attack(totals, stats.MinMagic ?? stats.MinHit, AttackKind.Magical),
            MaxMagic = Attack(totals, stats.MaxMagic ?? stats.MaxHit, AttackKind.Magical),
            AttackPercent = new AttackByKind(stats.AttackPercent.Melee + totals.DamageAll + totals.DamageMelee,
                stats.AttackPercent.Ranged + totals.DamageAll + totals.DamageRanged,
                stats.AttackPercent.Magical + totals.DamageAll + totals.DamageMagical),
            EnemyFireResistance = stats.EnemyFireResistance + totals.FoeAll + totals.FoeFire,
            EnemyWaterResistance = stats.EnemyWaterResistance + totals.FoeAll + totals.FoeWater,
            EnemyLightResistance = stats.EnemyLightResistance + totals.FoeAll + totals.FoeLight,
            EnemyDarkResistance = stats.EnemyDarkResistance + totals.FoeAll + totals.FoeDark,
            HitRate = HitRate(totals, stats.HitRate, main),
            DistanceRate = HitRate(totals, stats.DistanceRate, secondary),
            CriticalChance = stats.CriticalChance + totals.CritInflicting,
            CriticalRate = stats.CriticalRate + totals.CritDamage,
            DistanceCriticalChance = stats.DistanceCriticalChance + totals.CritInflicting,
            DistanceCriticalRate = stats.DistanceCriticalRate + totals.CritDamage,
            Defence = totals.DefenceNullified || totals.MeleeDefenceNullified ? 0 : ByPercent(ByFactor(stats.Defence + totals.DefenceAll + totals.DefenceMelee, totals.FactorDefenceAll + totals.FactorDefenceMelee), totals.DefencePercent + totals.DefenceMeleePercent),
            DistanceDefence = totals.DefenceNullified || totals.RangedDefenceNullified ? 0 : ByPercent(ByFactor(stats.DistanceDefence + totals.DefenceAll + totals.DefenceRanged, totals.FactorDefenceAll + totals.FactorDefenceRanged), totals.DefencePercent + totals.DefenceRangedPercent),
            MagicDefence = totals.DefenceNullified || totals.MagicDefenceNullified ? 0 : ByPercent(ByFactor(stats.MagicDefence + totals.DefenceAll + totals.DefenceMagical, totals.FactorDefenceAll + totals.FactorDefenceMagical), totals.DefencePercent + totals.DefenceMagicPercent),
            ArmourDefence = totals.DefenceNullified || totals.MeleeDefenceNullified ? 0 : stats.ArmourDefence,
            ArmourDistanceDefence = totals.DefenceNullified || totals.RangedDefenceNullified ? 0 : stats.ArmourDistanceDefence,
            ArmourMagicDefence = totals.DefenceNullified || totals.MagicDefenceNullified ? 0 : stats.ArmourMagicDefence,
            DefenceDodge = ByPercent(stats.DefenceDodge + totals.Dodge + totals.DodgeMelee, totals.DodgePercent),
            DistanceDefenceDodge = ByPercent(stats.DistanceDefenceDodge + totals.Dodge + totals.DodgeRanged, totals.DodgePercent),
            // "All" adds to each of the four rather than living in a fifth field: the
            // damage step reads one resistance, picked by the attacker's element, and a
            // separate total would have to be remembered at every one of those reads.
            FireResistance = stats.FireResistance + totals.ResistAll + totals.ResistFire,
            WaterResistance = stats.WaterResistance + totals.ResistAll + totals.ResistWater,
            LightResistance = stats.LightResistance + totals.ResistAll + totals.ResistLight,
            DarkResistance = stats.DarkResistance + totals.ResistAll + totals.ResistDark,
            FireResistancePercent = stats.FireResistancePercent + totals.ResistAllPercent + totals.ResistFirePercent,
            WaterResistancePercent = stats.WaterResistancePercent + totals.ResistAllPercent + totals.ResistWaterPercent,
            LightResistancePercent = stats.LightResistancePercent + totals.ResistAllPercent + totals.ResistLightPercent,
            DarkResistancePercent = stats.DarkResistancePercent + totals.ResistAllPercent + totals.ResistDarkPercent,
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
            DragonStrikes = totals.DragonStrikes,
            HeroStrike = Hero(totals),
            DamagePerCellPercent = stats.DamagePerCellPercent + totals.DamagePerCell,
            FinalCriticalDamagePercent = stats.FinalCriticalDamagePercent + totals.FinalCrit,
            FinalCriticalDamageTakenPercent = stats.FinalCriticalDamageTakenPercent + totals.FinalCritTaken,
            MaxHpPercentPerHit = stats.MaxHpPercentPerHit + totals.MaxHpPercentPerHit,
            CannotDodge = stats.CannotDodge || totals.CannotDodge,
            PhysicalAttacksMiss = stats.PhysicalAttacksMiss || totals.PhysicalAttacksMiss,
            ComboDamageTakenPercent = stats.ComboDamageTakenPercent + totals.ComboDamageTaken,
            NoCloseRangePenalty = stats.NoCloseRangePenalty || totals.NoCloseRangePenalty > 0,
            CannotDie = stats.CannotDie || totals.CannotDie,
            KeepsHp = stats.KeepsHp || totals.KeepsHp,
            HpLocked = stats.HpLocked || totals.HpLocked,
            AbsorbsBlows = totals.AbsorbsBlows,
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
            ElementalDamageTaken = totals.ElementalDamageTaken ?? stats.ElementalDamageTaken,
            LowUpgradeAttack = totals.LowUpgradeAttack ?? stats.LowUpgradeAttack,
            RaceAttack = totals.RaceAttack ?? stats.RaceAttack,
            RaceCritical = totals.RaceCritical ?? stats.RaceCritical,
            RaceDamage = totals.RaceDamage == null ? stats.RaceDamage : [.. stats.RaceDamage ?? [], .. totals.RaceDamage],
            ElementPercent = stats.ElementPercent + totals.ElementPercent(stats.Element),
            ElementNullified = totals.IsNullified(stats.Element),
            ElementBoosts = totals.ElementBoosts(),
            MonsterDamagePercent = stats.MonsterDamagePercent + totals.MonsterDamage,
            SealedVesselDamagePercent = stats.SealedVesselDamagePercent + totals.SealedVesselDamage,
            MonsterDamageTakenReducedPercent = stats.MonsterDamageTakenReducedPercent + totals.MonsterDamageTakenReduced,
            DefenceIgnoredChance = totals.DefenceIgnoredChance ?? stats.DefenceIgnoredChance,
            FairyElementChance = gear.FairyWorn ? totals.FairyElementChance ?? stats.FairyElementChance : null,
            DamageDealtPercent = stats.DamageDealtPercent + totals.DamageDealt,
            DamageTakenPercent = stats.DamageTakenPercent + totals.DamageTaken,
            PhysicalDamageTakenPercent = new AttackByKind(
                stats.PhysicalDamageTakenPercent.Melee + totals.PhysicalTakenAll + totals.PhysicalTakenMelee,
                stats.PhysicalDamageTakenPercent.Ranged + totals.PhysicalTakenAll + totals.PhysicalTakenRanged,
                stats.PhysicalDamageTakenPercent.Magical + totals.PhysicalTakenAll + totals.PhysicalTakenMagical),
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

    // A monster or NosMate has one set of numbers for every kind of attack, so its first set takes the
    // melee bonuses and its second one the ranged bonuses.
    private static (AttackKind Main, AttackKind Secondary) WeaponKindsOf(CombatStats stats) => stats.IsPlayer
        ? (DamageCalculator.WeaponKind(stats.Class, false), DamageCalculator.WeaponKind(stats.Class, true))
        : (AttackKind.Melee, AttackKind.Ranged);

    private static int Attack(CardStatTotals totals, int attack, AttackKind kind)
    {
        var (flat, factor) = kind switch
        {
            AttackKind.Ranged => (totals.AttackRanged, totals.FactorAttackRanged),
            AttackKind.Magical => (totals.AttackMagical, totals.FactorAttackMagical),
            _ => (totals.AttackMelee, totals.FactorAttackMelee),
        };
        return ByFactor(attack + totals.AttackAll + flat, totals.FactorAttackAll + factor);
    }

    private static int HitRate(CardStatTotals totals, int hitRate, AttackKind kind) => ByPercent(hitRate + FlatHitRate(totals, kind),
        totals.HitRatePercent + (kind == AttackKind.Magical ? totals.ConcentrationPercent : 0));

    private static int FlatHitRate(CardStatTotals totals, AttackKind kind) => totals.HitRate + kind switch
    {
        AttackKind.Ranged => totals.HitRateRanged,
        AttackKind.Magical => totals.Concentration,
        _ => totals.HitRateMelee,
    };

    private static HeroStrike? Hero(CardStatTotals totals) => totals.HeroChance == 0
        ? null
        : new HeroStrike(totals.HeroChance + totals.HeroChanceIncrease,
            ByPercent(totals.HeroDamagePercent, totals.HeroAttackPercent), totals.HeroCardId);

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

    // The attacker's stats for one skill: what the skill carries for its own hit, on top of what its caster holds.
    public static CombatStats ForSkill(CombatStats stats, SkillInfo skill)
    {
        var totals = new CardStatTotals { CritInflictedOverride = stats.CriticalChanceOverride };
        foreach (var card in skill.BCards.Concat(skill.ChargeBCards ?? []))
        {
            BCardEffectDispatch.ApplyOwnHit(new BCardStatContext(totals, card, null, stats.Level, stats.Buffs ?? []));
        }

        foreach (var bonus in stats.SkillBonuses ?? [])
        {
            if (bonus.SkillVnum == skill.SkillVnum)
            {
                totals.CritInflicting += bonus.CriticalChance;
                totals.DamageDealt += bonus.DamagePercent;
            }
        }

        var (main, secondary) = WeaponKindsOf(stats);
        return CarryingTheSkillsElement(stats, skill, totals) with
        {
            SkillAttack = new AttackByKind(totals.AttackAll + totals.AttackMelee, totals.AttackAll + totals.AttackRanged,
                totals.AttackAll + totals.AttackMagical),
            HitRate = stats.HitRate + FlatHitRate(totals, main),
            DistanceRate = stats.DistanceRate + FlatHitRate(totals, secondary),
            GuaranteedHitChance = stats.GuaranteedHitChance + totals.GuaranteedHit,
            DamageDealtPercent = stats.DamageDealtPercent + totals.DamageDealt,
            PvpAttackPercent = stats.PvpAttackPercent + totals.PvpAttack,
            CriticalChance = stats.CriticalChance + totals.CritInflicting,
            DistanceCriticalChance = stats.DistanceCriticalChance + totals.CritInflicting,
            CriticalRate = stats.CriticalRate + totals.CritDamage,
            DistanceCriticalRate = stats.DistanceCriticalRate + totals.CritDamage,
            CriticalChanceOverride = totals.CritInflictedOverride,
            DamagePerCellPercent = stats.DamagePerCellPercent + totals.DamagePerCell,
            PhysicalAttacksMiss = stats.PhysicalAttacksMiss || totals.PhysicalAttacksMiss,
            ComboDamageTakenPercent = stats.ComboDamageTakenPercent + totals.ComboDamageTaken,
            NoCloseRangePenalty = stats.NoCloseRangePenalty || totals.NoCloseRangePenalty > 0,
            CannotKill = stats.CannotKill || totals.CannotKill,
            EnemyFireResistance = stats.EnemyFireResistance + totals.FoeAll + totals.FoeFire,
            EnemyWaterResistance = stats.EnemyWaterResistance + totals.FoeAll + totals.FoeWater,
            EnemyLightResistance = stats.EnemyLightResistance + totals.FoeAll + totals.FoeLight,
            EnemyDarkResistance = stats.EnemyDarkResistance + totals.FoeAll + totals.FoeDark,
            RaceAttack = Both(stats.RaceAttack, totals.RaceAttack),
            RaceCritical = Both(stats.RaceCritical, totals.RaceCritical),
            ChanceDamage = Both(stats.ChanceDamage, totals.ChanceDamage),
            AttackPowerChance = Both(stats.AttackPowerChance, totals.AttackPowerChance),
            DefenceIgnoredChance = Both(stats.DefenceIgnoredChance, totals.DefenceIgnoredChance),
        };
    }

    // A monster's skill with an element of its own hits with that element, at the monster's rate, and what the
    // monster's cards do to that element counts.
    private static CombatStats CarryingTheSkillsElement(CombatStats stats, SkillInfo skill, CardStatTotals totals)
    {
        if (!stats.IsMonster || skill.Element == 0 || skill.Element == stats.Element)
        {
            return stats with { ElementalAttack = stats.ElementalAttack + totals.ElementalAttack(stats.Element) };
        }

        var held = stats.ElementBoosts.Of(skill.Element);
        return stats with
        {
            Element = skill.Element,
            ElementPercent = held.Percent,
            ElementNullified = held.IsNullified,
            ElementalAttack = held.Points + totals.ElementalAttack(skill.Element),
        };
    }

    private static IReadOnlyList<T>? Both<T>(IReadOnlyList<T>? held, List<T>? added) =>
        held == null || added == null ? held ?? added : [.. held, .. added];

    public static int ScaleByLevel(BCardDto card, int level)
    {
        // IsLevelScaled + IsLevelDivided together means "first/level",
        // IsLevelScaled alone means "first * level". Default path uses FirstData as-is.
        if (!card.IsLevelScaled) return card.FirstData;
        // The client writes a share of a bar as "(Player Level/5)%", but gives the same 20 % at every level.
        if (card.IsLevelDivided && card.FirstData > 0 && BCardVitals.TryGet(card.Effect(), out var vital) && vital.Basis != VitalBasis.Fixed) return 100 / card.FirstData;
        if (card.IsLevelDivided) return card.FirstData == 0 ? 0 : Math.Max(1, level / Math.Max(1, card.FirstData));
        return card.FirstData * Math.Max(1, level);
    }

    public static int ScaleSecondByLevel(BCardDto card, int level) =>
        card.IsSecondLevelScaled ? card.SecondData * Math.Max(1, level) : card.SecondData;
}
