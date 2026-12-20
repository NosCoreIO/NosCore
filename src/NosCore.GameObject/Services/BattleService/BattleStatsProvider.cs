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
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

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
                => partner.Mate.GearStats(owner.InventoryService),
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
            MateComponentBundle mate => mate.FamilyBonusBCards(sessionRegistry),
            INonPlayableEntity { NpcMonster: { } monster } and not MateComponentBundle => MonsterPassives(monster.NpcMonsterVNum),
            _ => Array.Empty<BCardDto>(),
        };

        return ApplyCards(withGear, buffService.GetActiveBuffs(entity), gear, passives, entity);
    }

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

    // Buff folding: we scan each active card's BCards
    // once, summing +/− per (Type, SubType) pair, then inject the net effect into the
    // CombatStats record. Unknown BCard types fall through silently so content can ship
    // them ahead of server-side handling.
    private static CombatStats ApplyCards(CombatStats stats, IReadOnlyCollection<BuffInstance> buffs,
        EquipmentService.EquipmentStats gear, IReadOnlyList<BCardDto> passives, IAliveEntity target)
    {
        var equipment = gear.BCards;
        stats = stats with { Buffs = buffs, HpPercent = target.MaxHp <= 0 ? 100 : (int)((long)target.Hp * 100 / target.MaxHp) };
        if (buffs.Count == 0 && equipment.Count == 0 && passives.Count == 0) return stats;

        var totals = new CardTotals();

        // 108/31 and 11/51: the final critical damage dealt grows, and taken shrinks, with each
        // critical hit landed or taken while the card lasts.
        foreach (var buff in buffs)
        {
            foreach (var card in buff.BCards)
            {
                switch (card.Effect())
                {
                    case BCardEffect.IncreaseCritDamageWithCount:
                        totals.FinalCrit += card.FirstData * Math.Min(buff.CriticalHitsLanded, card.SecondData);
                        break;
                    case BCardEffect.BlockCriticalDamageReducedPerHit:
                        totals.FinalCritTaken -= card.FirstData * Math.Min(buff.CriticalHitsTaken, card.SecondData);
                        break;
                }
            }
        }

        foreach (var source in CardSources(buffs, equipment, passives))
        {
            foreach (var card in source)
            {
                var effect = card.Effect();
                if (DamageChances.TryGetValue(effect, out var chance))
                {
                    var percent = chance.Increased ? card.SecondData : -card.SecondData;
                    (totals.ChanceDamage ??= []).Add(new ChanceDamage(card.FirstData, percent, chance.Scope, chance.Element));
                }
                else if (effect is BCardEffect.IncreaseFairyElementOnAttack or BCardEffect.DecreaseFairyElementOnAttack)
                {
                    var points = effect == BCardEffect.IncreaseFairyElementOnAttack ? card.SecondData : -card.SecondData;
                    (totals.FairyElementChance ??= []).Add(new ChanceDamage(card.FirstData, points));
                }
                else if (effect == BCardEffect.StealBuffIgnoreDefenceChance)
                {
                    (totals.DefenceIgnoredChance ??= []).Add(new ChanceDamage(card.FirstData, card.SecondData));
                }
                else if (effect == BCardEffect.StealBuffReduceCriticalReceivedChance)
                {
                    (totals.CriticalDamageReceivedChance ??= []).Add(new ChanceDamage(card.FirstData, -card.SecondData));
                }
                else if (effect == BCardEffect.SpecialDamageAndExplosionsSurroundingDamage)
                {
                    totals.SurroundingChance += card.FirstData;
                    totals.SurroundingRadius = Math.Max(totals.SurroundingRadius, (int)card.SecondData);
                }
                else if (effect == BCardEffect.SpecialDamageAndExplosionsExplosionCauses)
                {
                    totals.ExplosionRadius = Math.Max(totals.ExplosionRadius, (int)card.FirstData);
                    totals.ExplosionDamage += card.SecondData;
                }
                else if (LocationDamage(effect, card, target) is { } locationDamage)
                {
                    totals.MonsterDamage += locationDamage;
                    totals.SealedVesselDamage += SealedVesselDamage(effect, card);
                }
                else if (effect is BCardEffect.RainbowBattleDamageAndSpeedBoost or BCardEffect.RainbowBattleDamageAndSpeedReduced)
                {
                    if (target.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance)
                    {
                        totals.PvpAttack += effect == BCardEffect.RainbowBattleDamageAndSpeedBoost ? card.FirstData : -card.FirstData;
                    }
                }
                else if (GlacernonPvp.TryGetValue(effect, out var glacernonPvp))
                {
                    if (target.MapInstance?.IsAct4 == true)
                    {
                        glacernonPvp(totals, card.FirstData);
                    }
                }
                else if (ActDamageTakenReduction(effect, card, target) is { } reduction)
                {
                    totals.MonsterDamageTakenReduced += reduction;
                }
                else if (RaceAttack.FromBCard(card) is { } raceAttack)
                {
                    (totals.RaceAttack ??= []).Add(raceAttack);
                }
                else if (RaceDamage.FromBCard(card) is { } raceDamage)
                {
                    (totals.RaceDamage ??= []).Add(raceDamage);
                }
                else if (effect is BCardEffect.DamageIncreasedOnLowHpTarget)
                {
                    (totals.LowHpTargetDamage ??= []).Add(new LowHpTargetDamage(card.FirstData, card.SecondData));
                }
                else if (effect is BCardEffect.AllHardcoreRaidsDefence)
                {
                    totals.DefencePercent += InHardcoreRaid(target) ? card.FirstData : 0;
                }
                else if (DamageTakenChances.TryGetValue(effect, out var taken))
                {
                    var percent = taken.Increased ? card.SecondData : -card.SecondData;
                    (totals.ChanceDamageTaken ??= []).Add(new ChanceDamageTaken(card.FirstData, percent, taken.Kind, taken.Element));
                }
                else if (LowLevelDamageTakenCards.TryGetValue(effect, out var lowLevel))
                {
                    var percent = lowLevel.Increased ? card.SecondData : -card.SecondData;
                    (totals.LowLevelDamageTaken ??= []).Add(new LowLevelDamageTaken(card.FirstData, percent, lowLevel.Kind));
                }
                else if (effect is BCardEffect.MultAttackDamageTakenReducedByMissingHp or BCardEffect.MultAttackDamageDealtIncreasedByMissingHp)
                {
                    var share = card.FirstData > 0 ? MissingHpPercent(target) / card.FirstData : 0;
                    if (effect == BCardEffect.MultAttackDamageTakenReducedByMissingHp)
                    {
                        totals.DamageTaken -= share;
                    }
                    else
                    {
                        totals.DamageDealt += share;
                    }
                }
                else if (effect is BCardEffect.MultDefenceDamageReducedPerDebuffStack or BCardEffect.MultDefenceDamageIncreasedPerDebuffStack)
                {
                    var stacks = buffs.Count(buff => buff.BuffType == BuffType.Bad);
                    var share = Math.Min(card.FirstData * stacks, card.SecondData);
                    totals.DamageTaken += effect == BCardEffect.MultDefenceDamageReducedPerDebuffStack ? -share : share;
                }
                else if (effect is BCardEffect.TeamArenaBuffLowHpDamageReduction or BCardEffect.TeamArenaBuffLowHpAttackBonus)
                {
                    if (IsBelowHpPercent(target, card.FirstData))
                    {
                        if (effect == BCardEffect.TeamArenaBuffLowHpDamageReduction)
                        {
                            totals.DamageTaken -= card.SecondData;
                        }
                        else
                        {
                            totals.DamageAll += card.SecondData;
                        }
                    }
                }
                else if (SkillBonusOf(effect, card) is { } skillBonus)
                {
                    (totals.SkillBonuses ??= []).Add(skillBonus);
                }
                else if (effect == BCardEffect.TeamArenaBuffSecondBasicAttackChance)
                {
                    totals.SecondBasicAttackChance += card.FirstData;
                    totals.SecondBasicAttackPercent = Math.Max(totals.SecondBasicAttackPercent, card.SecondData);
                }
                else if (effect == BCardEffect.AbsorbedSpiritFairyElementWhenActive)
                {
                    if (buffs.Any(buff => buff.CardId == card.SecondData))
                    {
                        totals.FairyElement += card.FirstData;
                    }
                }
                else if (effect == BCardEffect.AttackAndDefencePerDebuff)
                {
                    var share = card.FirstData * buffs.Count(buff => buff.BuffType == BuffType.Bad);
                    totals.DamageAll += share;
                    totals.DefencePercent += share;
                }
                else if (CardEffects.TryGetValue(effect, out var apply))
                {
                    apply(totals, ScaleByLevel(card, target.Level));
                }
            }
        }

        // Fold element-specific flat bonuses into ElementRate based on attacker's own
        // element. Non-matching element buffs don't apply.
        var elementFlatBonus = totals.ElementAll + stats.Element switch
        {
            1 => totals.ElementFire,
            2 => totals.ElementWater,
            3 => totals.ElementLight,
            4 => totals.ElementDark,
            _ => 0,
        };
        if (gear.FairyWorn)
        {
            elementFlatBonus += totals.FairyElement;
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
            ElementRate = stats.ElementRate + elementFlatBonus,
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
            DamagePerCellPercent = stats.DamagePerCellPercent + totals.DamagePerCell,
            FinalCriticalDamagePercent = stats.FinalCriticalDamagePercent + totals.FinalCrit,
            FinalCriticalDamageTakenPercent = stats.FinalCriticalDamageTakenPercent + totals.FinalCritTaken,
            MaxHpPercentPerHit = stats.MaxHpPercentPerHit + totals.MaxHpPercentPerHit,
            CannotDodge = stats.CannotDodge || totals.CannotDodge,
            NoCloseRangePenalty = stats.NoCloseRangePenalty || totals.NoCloseRangePenalty > 0,
            CannotDie = stats.CannotDie || totals.CannotDie,
            CannotKill = stats.CannotKill || totals.CannotKill,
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

    // A whole factor, the way types 34 and 35 state it: the negative half divides rather
    // than subtracting, and zero is not a factor.
    private static int ByFactor(int value, int factor) => factor switch
    {
        > 0 => value * factor,
        < 0 => value / -factor,
        _ => value,
    };

    // A "never" on the same entity outlasts any "always" or chance it also carries.
    private static int Override(int? current, int chance) => current == 0 ? 0 : Math.Max(current ?? 0, chance);

    private static int ByPercent(int value, int percent) => value * (100 + percent) / 100;

    // Type 108 subtype 21: "(percent of HP missing * %s/100)%% probability of dodging attacks".
    private static int MissingHpPercent(IAliveEntity entity) =>
        entity.MaxHp <= 0 ? 0 : (int)((long)(entity.MaxHp - entity.Hp) * 100 / entity.MaxHp);

    private static SkillBonus? SkillBonusOf(BCardEffect effect, BCardDto card) => effect switch
    {
        BCardEffect.AbsorptionAndPowerSkillDamageIncreasedSkill => new SkillBonus((short)card.SecondData, card.FirstData, 0),
        BCardEffect.AbsorptionAndPowerSkillDamageDecreasedSkill => new SkillBonus((short)card.SecondData, -card.FirstData, 0),
        BCardEffect.AbsorptionAndPowerSkillCriticalIncreasedSkill => new SkillBonus((short)card.SecondData, 0, card.FirstData),
        BCardEffect.AbsorptionAndPowerSkillCriticalDecreasedSkill => new SkillBonus((short)card.SecondData, 0, -card.FirstData),
        _ => null,
    };

    private static bool IsBelowHpPercent(IAliveEntity entity, int percent) =>
        entity.MaxHp > 0 && (long)entity.Hp * 100 < (long)entity.MaxHp * percent;

    private static int? ActDamageTakenReduction(BCardEffect effect, BCardDto card, IAliveEntity holder)
    {
        var map = holder.MapInstance;
        return effect switch
        {
            BCardEffect.DodgeAndDefencePercentAct8MonsterDamageTakenReduced => InAct(map, 8) ? ScaleByLevel(card, holder.Level) : 0,
            BCardEffect.Act9MonsterDamageTakenReduced => InAct(map, 9) ? ScaleByLevel(card, holder.Level) : 0,
            BCardEffect.Act10MonsterDamageTakenReduced => InAct(map, 10) ? ScaleByLevel(card, holder.Level) : 0,
            _ => null,
        };
    }

    // Raids are instances of their own, so a base map of the act is the only place these count.
    private static bool InAct(MapInstance? map, byte act) =>
        map is { MapInstanceType: MapInstanceType.BaseMapInstance } && map.ExpansionAct == act;

    private static bool InHardcoreRaid(IAliveEntity holder) =>
        holder.MapInstance?.MapInstanceType == MapInstanceType.RaidInstance && holder is PlayerComponentBundle { Group.IsHardcore: true };

    // Damage bonuses that only count where the holder is fighting: 10/51, 123/51 and 128/31 in Acts 8 to 10, 131/11 in raids,
    // 127/11 in the raid it names, 127/21 in hardcore raids, 90/21 and 101/1x in the Land of Death, and the second value of
    // 90/41 and 127/4x in Glacernon. Null for any other card.
    private static int? LocationDamage(BCardEffect effect, BCardDto card, IAliveEntity holder)
    {
        var map = holder.MapInstance;
        return effect switch
        {
            BCardEffect.RaidAttackIncreased => map?.MapInstanceType is MapInstanceType.RaidInstance
                or MapInstanceType.FamilyRaidInstance ? card.FirstData : 0,
            BCardEffect.NamedRaidAndHardcoreAttack => map?.RaidNumber == card.FirstData ? card.SecondData : 0,
            BCardEffect.IncreaseDamageVsSealed => map?.MapInstanceType == MapInstanceType.LodInstance ? card.SecondData : 0,
            BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters => map?.IsAct4 == true ? card.SecondData : 0,
            BCardEffect.IncreaseDamageToLODMonster => map?.MapInstanceType == MapInstanceType.LodInstance ? card.FirstData : 0,
            BCardEffect.DecreaseDamageToLODMonster => map?.MapInstanceType == MapInstanceType.LodInstance ? -card.FirstData : 0,
            BCardEffect.AttackInSealedVesselsAndGlacernon => map?.IsAct4 == true ? card.SecondData : 0,
            BCardEffect.AttackReducedInSealedVesselsAndGlacernon => map?.IsAct4 == true ? -card.SecondData : 0,
            BCardEffect.AllHardcoreRaidsAttack => InHardcoreRaid(holder) ? card.FirstData : 0,
            BCardEffect.DodgeAndDefencePercentAct8MonsterDamageIncreased => InAct(map, 8) ? ScaleByLevel(card, holder.Level) : 0,
            BCardEffect.Act9MonsterDamageIncreased => InAct(map, 9) ? ScaleByLevel(card, holder.Level) : 0,
            BCardEffect.Act10MonsterDamageIncreased => InAct(map, 10) ? ScaleByLevel(card, holder.Level) : 0,
            _ => null,
        };
    }

    // The first value of 90/21, 90/41 and 127/41 counts against monsters released from a Sealed Vessel, wherever they are.
    private static int SealedVesselDamage(BCardEffect effect, BCardDto card) => effect switch
    {
        BCardEffect.IncreaseDamageVsSealed
            or BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters
            or BCardEffect.AttackInSealedVesselsAndGlacernon => card.FirstData,
        BCardEffect.AttackReducedInSealedVesselsAndGlacernon => -card.FirstData,
        _ => 0,
    };

    private sealed class CardTotals
    {
        public int AttackAll, AttackMelee, AttackRanged, AttackMagical;
        public int DamageAll, DamageMelee, DamageRanged, DamageMagical;
        public int CritInflicting, CritDamage, CritReceived, CritReceivedChance;
        public int DefenceAll, DefenceMelee, DefenceRanged, DefenceMagical;
        public int FactorAttackAll, FactorAttackMelee, FactorAttackRanged, FactorAttackMagical;
        public int FactorDefenceAll, FactorDefenceMelee, FactorDefenceRanged, FactorDefenceMagical;
        public int HitRate, HitRateMelee, HitRateRanged, HitRatePercent, Dodge, DodgeMelee, DodgeRanged, DodgePercent, Morale;
        public int AttackLevel, DefenceLevel;
        public bool DefenceNullified, MeleeDefenceNullified, RangedDefenceNullified, MagicDefenceNullified;
        public bool CannotDodge, CannotDie, CannotKill, Hidden;
        public int NoCloseRangePenalty;
        public int HiddenTargetDamage, HiddenAttackerDamageTaken;
        public int MoraleLocked, IgnoresEnemyMorale;
        public int? CritInflictedOverride, CritReceivedOverride;
        public int PvpAttack, PvpDefence, PvpDodge, AngelDamage, DemonDamage;
        public int DamageDealt, DamageTaken, AttackByMagicDefence;
        public int FoeAll, FoeFire, FoeWater, FoeLight, FoeDark;
        public int ResistAll, ResistFire, ResistWater, ResistLight, ResistDark;
        public int ElementAll, ElementFire, ElementWater, ElementLight, ElementDark;
        public int ElementPercentAll, ElementPercentFire, ElementPercentWater, ElementPercentLight, ElementPercentDark;
        public int MonsterDamage, MonsterDamageTakenReduced, SealedVesselDamage;
        public int FairyElement, DamagePerCell, SecondBasicAttackChance, SecondBasicAttackPercent;
        public int GuaranteedHit, GuaranteedDodge, DodgeByMissingHp;
        public int OnyxDragon, ForcedMovementResistance, SurroundingChance, SurroundingRadius, ExplosionRadius, ExplosionDamage, Ambush;
        public int FinalCrit, FinalCritTaken;
        public int DefencePercent, DefenceMeleePercent, DefenceRangedPercent, DefenceMagicPercent, MaxHpPercentPerHit;
        public List<ChanceDamage>? ChanceDamage;
        public List<ChanceDamageTaken>? ChanceDamageTaken;
        public List<LowLevelDamageTaken>? LowLevelDamageTaken;
        public List<ChanceDamage>? DefenceIgnoredChance;
        public List<ChanceDamage>? FairyElementChance;
        public List<ChanceDamage>? CriticalDamageReceivedChance;
        public List<RaceAttack>? RaceAttack;
        public List<RaceDamage>? RaceDamage;
        public List<SkillBonus>? SkillBonuses;
        public List<LowHpTargetDamage>? LowHpTargetDamage;
    }

    private static readonly FrozenDictionary<BCardEffect, (ChanceDamageScope Scope, byte Element, bool Increased)> DamageChances =
        new Dictionary<BCardEffect, (ChanceDamageScope Scope, byte Element, bool Increased)>
        {
            [BCardEffect.CriticalDamageIncreasingPropability] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.CriticalDamageReducingPropability] = (ChanceDamageScope.AnyHit, 0, false),
            [BCardEffect.IncreaseDamageIncreasingPropability] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.IncreaseDamageDecreasingPropability] = (ChanceDamageScope.AnyHit, 0, false),
            [BCardEffect.IncreaseDamageVsHigherLevelMonster] = (ChanceDamageScope.MonsterOfSameOrHigherLevel, 0, true),
            [BCardEffect.DecreaseDamageVsHigherLevelMonster] = (ChanceDamageScope.MonsterOfHigherLevel, 0, false),
            [BCardEffect.FireAttackDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 1, true),
            [BCardEffect.FireAttackDamageReducedChance] = (ChanceDamageScope.ElementalHit, 1, false),
            [BCardEffect.AllElementalDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 0, true),
            [BCardEffect.AllElementalDamageReducedChance] = (ChanceDamageScope.ElementalHit, 0, false),
            [BCardEffect.LionLoaDamageChance] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.EagleLoaDamageChance] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.SnakeLoaDamageChance] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.BearLoaDamageChance] = (ChanceDamageScope.AnyHit, 0, true),
            [BCardEffect.FireDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 1, true),
            [BCardEffect.FireDamageReducedChance] = (ChanceDamageScope.ElementalHit, 1, false),
            [BCardEffect.WaterDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 2, true),
            [BCardEffect.WaterDamageReducedChance] = (ChanceDamageScope.ElementalHit, 2, false),
            [BCardEffect.LightDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 3, true),
            [BCardEffect.LightDamageReducedChance] = (ChanceDamageScope.ElementalHit, 3, false),
            [BCardEffect.ShadowDamageIncreasedChance] = (ChanceDamageScope.ElementalHit, 4, true),
            [BCardEffect.ShadowDamageReducedChance] = (ChanceDamageScope.ElementalHit, 4, false),
        }.ToFrozenDictionary();

    private static readonly FrozenDictionary<BCardEffect, (AttackKind? Kind, byte? Element, bool Increased)> DamageTakenChances =
        new Dictionary<BCardEffect, (AttackKind? Kind, byte? Element, bool Increased)>
        {
            [BCardEffect.DamageTakenChanceAllIncreased] = (null, null, true),
            [BCardEffect.DamageTakenChanceAllDecreased] = (null, null, false),
            [BCardEffect.DamageTakenChanceMeleeIncreased] = (AttackKind.Melee, null, true),
            [BCardEffect.DamageTakenChanceMeleeDecreased] = (AttackKind.Melee, null, false),
            [BCardEffect.DamageTakenChanceRangedIncreased] = (AttackKind.Ranged, null, true),
            [BCardEffect.DamageTakenChanceRangedDecreased] = (AttackKind.Ranged, null, false),
            [BCardEffect.DamageTakenChanceMagicalIncreased] = (AttackKind.Magical, null, true),
            [BCardEffect.DamageTakenChanceMagicalDecreased] = (AttackKind.Magical, null, false),
            [BCardEffect.FireDamageTakenIncreasedChance] = (null, 1, true),
            [BCardEffect.FireDamageTakenReducedChance] = (null, 1, false),
            [BCardEffect.WaterDamageTakenIncreasedChance] = (null, 2, true),
            [BCardEffect.WaterDamageTakenReducedChance] = (null, 2, false),
            [BCardEffect.LightDamageTakenIncreasedChance] = (null, 3, true),
            [BCardEffect.LightDamageTakenReducedChance] = (null, 3, false),
            [BCardEffect.ShadowDamageTakenIncreasedChance] = (null, 4, true),
            [BCardEffect.ShadowDamageTakenReducedChance] = (null, 4, false),
        }.ToFrozenDictionary();

    // FirstData is the level margin, SecondData the percentage: an attacker below the bearer's level
    // plus the margin deals that much more or less.
    private static readonly FrozenDictionary<BCardEffect, (AttackKind? Kind, bool Increased)> LowLevelDamageTakenCards =
        new Dictionary<BCardEffect, (AttackKind? Kind, bool Increased)>
        {
            [BCardEffect.AbsorptionAllAttackIncreased] = (null, true),
            [BCardEffect.AbsorptionAllAttackDecreased] = (null, false),
            [BCardEffect.AbsorptionMeleeAttackIncreased] = (AttackKind.Melee, true),
            [BCardEffect.AbsorptionMeleeAttacklDecreased] = (AttackKind.Melee, false),
            [BCardEffect.AbsorptionRangedAttackIncreased] = (AttackKind.Ranged, true),
            [BCardEffect.AbsorptionRangedAttackDecreased] = (AttackKind.Ranged, false),
            [BCardEffect.AbsorptionMagicalAttackIncreased] = (AttackKind.Magical, true),
            [BCardEffect.AbsorptionMagicalAttacksDecreased] = (AttackKind.Magical, false),
        }.ToFrozenDictionary();

    // PvP bonuses that only count while the holder is in Glacernon.
    private static readonly FrozenDictionary<BCardEffect, Action<CardTotals, int>> GlacernonPvp =
        new Dictionary<BCardEffect, Action<CardTotals, int>>
        {
            [BCardEffect.GlacernonPvpAttackIncreased] = (t, v) => t.PvpAttack += v,
            [BCardEffect.GlacernonPvpAttackReduced] = (t, v) => t.PvpAttack -= v,
            [BCardEffect.GlacernonPvpDamageIncreased] = (t, v) => t.PvpAttack += v,
            [BCardEffect.GlacernonPvpDamageTakenReduced] = (t, v) => t.PvpDefence += v,
        }.ToFrozenDictionary();

    private static readonly FrozenDictionary<BCardEffect, Action<CardTotals, int>> CardEffects =
        new Dictionary<BCardEffect, Action<CardTotals, int>>
        {
            [BCardEffect.AttackPowerAllAttacksIncreased] = (t, v) => t.AttackAll += v,
            [BCardEffect.LightAndShadowAdditionalDamageWhenHidden] = (t, v) => t.Ambush += v,
            [BCardEffect.SpecialActionsHide] = (t, _) => t.Hidden = true,
            [BCardEffect.FalconSkillHide] = (t, _) => t.Hidden = true,
            [BCardEffect.IncreaseDamageVsHidden] = (t, v) => t.HiddenTargetDamage += v,
            [BCardEffect.IncreaseDamageFromHidden] = (t, v) => t.HiddenAttackerDamageTaken += v,
            [BCardEffect.DecreaseDamageFromHidden] = (t, v) => t.HiddenAttackerDamageTaken -= v,
            [BCardEffect.AttackPowerAllAttacksDecreased] = (t, v) => t.AttackAll -= v,
            [BCardEffect.AttackPowerMeleeAttacksIncreased] = (t, v) => t.AttackMelee += v,
            [BCardEffect.AttackPowerMeleeAttacksDecreased] = (t, v) => t.AttackMelee -= v,
            [BCardEffect.AttackPowerRangedAttacksIncreased] = (t, v) => t.AttackRanged += v,
            [BCardEffect.AttackPowerRangedAttacksDecreased] = (t, v) => t.AttackRanged -= v,
            [BCardEffect.AttackPowerMagicalAttacksIncreased] = (t, v) => t.AttackMagical += v,
            [BCardEffect.AttackPowerMagicalAttacksDecreased] = (t, v) => t.AttackMagical -= v,

            [BCardEffect.SpecialDefenceAllDefenceNullified] = (t, _) => t.DefenceNullified = true,
            [BCardEffect.SpecialDefenceMeleeDefenceNullified] = (t, _) => t.MeleeDefenceNullified = true,
            [BCardEffect.SpecialDefenceRangedDefenceNullified] = (t, _) => t.RangedDefenceNullified = true,
            [BCardEffect.SpecialDefenceMagicDefenceNullified] = (t, _) => t.MagicDefenceNullified = true,
            [BCardEffect.SpecialDefenceNoDefence] = (t, _) => t.CannotDodge = true,
            [BCardEffect.GuarantedDodgeRangedAttackNoPenalty] = (t, _) => t.NoCloseRangePenalty++,
            [BCardEffect.GuarantedDodgeRangedAttackNoPenaltyNegated] = (t, _) => t.NoCloseRangePenalty--,
            [BCardEffect.NoDefeatAndNoDamageDecreaseHpNoDeath] = (t, _) => t.CannotDie = true,
            [BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill] = (t, _) => t.CannotKill = true,

            [BCardEffect.SpecialCriticalAlwaysInflict] = (t, _) => t.CritInflictedOverride = Override(t.CritInflictedOverride, 100),
            [BCardEffect.SpecialCriticalNeverInflict] = (t, _) => t.CritInflictedOverride = 0,
            [BCardEffect.SpecialCriticalInflictingChancePercent] = (t, v) => t.CritInflictedOverride = Override(t.CritInflictedOverride, v),
            [BCardEffect.SpecialCriticalAlwaysReceives] = (t, _) => t.CritReceivedOverride = Override(t.CritReceivedOverride, 100),
            [BCardEffect.SpecialCriticalNeverReceives] = (t, _) => t.CritReceivedOverride = 0,
            [BCardEffect.SpecialCriticalReceivingChancePercent] = (t, v) => t.CritReceivedOverride = Override(t.CritReceivedOverride, v),

            [BCardEffect.DamageDamageIncreased] = (t, v) => t.DamageAll += v,
            [BCardEffect.DamageDamageDecreased] = (t, v) => t.DamageAll -= v,
            [BCardEffect.DamageMeleeIncreased] = (t, v) => t.DamageMelee += v,
            [BCardEffect.DamageMeleeDecreased] = (t, v) => t.DamageMelee -= v,
            [BCardEffect.DamageRangedIncreased] = (t, v) => t.DamageRanged += v,
            [BCardEffect.DamageRangedDecreased] = (t, v) => t.DamageRanged -= v,
            [BCardEffect.DamageMagicalIncreased] = (t, v) => t.DamageMagical += v,
            [BCardEffect.DamageMagicalDecreased] = (t, v) => t.DamageMagical -= v,

            [BCardEffect.CriticalInflictingIncreased] = (t, v) => t.CritInflicting += v,
            [BCardEffect.CriticalInflictingReduced] = (t, v) => t.CritInflicting -= v,
            [BCardEffect.CriticalDamageIncreased] = (t, v) => t.CritDamage += v,
            [BCardEffect.CriticalDamageIncreasedInflictingReduced] = (t, v) => t.CritDamage -= v,
            [BCardEffect.IncreaseAttackByMagicRes] = (t, v) => t.AttackByMagicDefence += v,
            [BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp] = (t, v) => t.PvpAttack += v,
            [BCardEffect.LeonaPassiveSkillAttackDecreasedInPvp] = (t, v) => t.PvpAttack -= v,
            [BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp] = (t, v) => t.PvpDefence += v,
            [BCardEffect.LeonaPassiveSkillDefenceDecreasedInPvp] = (t, v) => t.PvpDefence -= v,
            [BCardEffect.PvpDodgeIncreased] = (t, v) => t.PvpDodge += v,
            [BCardEffect.PvpDodgeReduced] = (t, v) => t.PvpDodge -= v,
            [BCardEffect.IncreaseDamageVsAngelPlayers] = (t, v) => t.AngelDamage += v,
            [BCardEffect.IncreaseDamageVsDemonPlayers] = (t, v) => t.DemonDamage += v,
            [BCardEffect.CriticalReceivingIncreased] = (t, v) => t.CritReceivedChance += v,
            [BCardEffect.CriticalReceivingDecreased] = (t, v) => t.CritReceivedChance -= v,
            [BCardEffect.CriticalDamageFromCriticalIncreased] = (t, v) => t.CritReceived += v,
            [BCardEffect.CriticalDamageFromCriticalDecreased] = (t, v) => t.CritReceived -= v,
            [BCardEffect.CountFinalCriticalDamageIncreased] = (t, v) => t.FinalCrit += v,
            [BCardEffect.CountCriticalDamageReduced] = (t, v) => t.FinalCrit -= v,
            [BCardEffect.CountCriticalDamageTakenIncreased] = (t, v) => t.FinalCritTaken += v,
            [BCardEffect.CountCriticalDamageTakenReduced] = (t, v) => t.FinalCritTaken -= v,

            [BCardEffect.DefenceAllIncreased] = (t, v) => t.DefenceAll += v,
            [BCardEffect.DefenceAllDecreased] = (t, v) => t.DefenceAll -= v,
            [BCardEffect.DefenceMeleeIncreased] = (t, v) => t.DefenceMelee += v,
            [BCardEffect.DefenceMeleeDecreased] = (t, v) => t.DefenceMelee -= v,
            [BCardEffect.DefenceRangedIncreased] = (t, v) => t.DefenceRanged += v,
            [BCardEffect.DefenceRangedDecreased] = (t, v) => t.DefenceRanged -= v,
            [BCardEffect.DefenceMagicalIncreased] = (t, v) => t.DefenceMagical += v,
            [BCardEffect.DefenceMagicalDecreased] = (t, v) => t.DefenceMagical -= v,

            // Types 34 and 35 state a factor, not a percentage: "attack power is
            // multiplied by %s". The values are small whole numbers, so folding them into
            // the percentage totals would turn a fivefold armour into a five per cent one.
            // The decreasing half divides.
            [BCardEffect.MultAttackAllAttackIncreased] = (t, v) => t.FactorAttackAll += v,
            [BCardEffect.MultAttackAllAttackDecreased] = (t, v) => t.FactorAttackAll -= v,
            [BCardEffect.MultAttackMeleeAttackIncreased] = (t, v) => t.FactorAttackMelee += v,
            [BCardEffect.MultAttackMeleeAttackDecreased] = (t, v) => t.FactorAttackMelee -= v,
            [BCardEffect.MultAttackRangedAttackIncreased] = (t, v) => t.FactorAttackRanged += v,
            [BCardEffect.MultAttackRangedAttackDecreased] = (t, v) => t.FactorAttackRanged -= v,
            [BCardEffect.MultAttackMagicalAttackIncreased] = (t, v) => t.FactorAttackMagical += v,
            [BCardEffect.MultAttackMagicalAttackDecreased] = (t, v) => t.FactorAttackMagical -= v,

            [BCardEffect.MultDefenceAllDefenceIncreased] = (t, v) => t.FactorDefenceAll += v,
            [BCardEffect.MultDefenceAllDefenceDecreased] = (t, v) => t.FactorDefenceAll -= v,
            [BCardEffect.MultDefenceMeleeDefenceIncreased] = (t, v) => t.FactorDefenceMelee += v,
            [BCardEffect.MultDefenceMeleeDefenceDecreased] = (t, v) => t.FactorDefenceMelee -= v,
            [BCardEffect.MultDefenceRangedDefenceIncreased] = (t, v) => t.FactorDefenceRanged += v,
            [BCardEffect.MultDefenceRangedDefenceDecreased] = (t, v) => t.FactorDefenceRanged -= v,
            [BCardEffect.MultDefenceMagicalDefenceIncreased] = (t, v) => t.FactorDefenceMagical += v,
            [BCardEffect.MultDefenceMagicalDefenceDecreased] = (t, v) => t.FactorDefenceMagical -= v,

            // Type 14, and the mirror of type 13: that one is the resistance of whoever
            // is being hit, this is what the one hitting does to it. Both end up in the
            // same subtraction in ComputeElementalDamage.
            [BCardEffect.EnemyElementResistanceAllIncreased] = (t, v) => t.FoeAll += v,
            [BCardEffect.EnemyElementResistanceAllDecreased] = (t, v) => t.FoeAll -= v,
            [BCardEffect.EnemyElementResistanceFireIncreased] = (t, v) => t.FoeFire += v,
            [BCardEffect.EnemyElementResistanceFireDecreased] = (t, v) => t.FoeFire -= v,
            [BCardEffect.EnemyElementResistanceWaterIncreased] = (t, v) => t.FoeWater += v,
            [BCardEffect.EnemyElementResistanceWaterDecreased] = (t, v) => t.FoeWater -= v,
            [BCardEffect.EnemyElementResistanceLightIncreased] = (t, v) => t.FoeLight += v,
            [BCardEffect.EnemyElementResistanceLightDecreased] = (t, v) => t.FoeLight -= v,
            [BCardEffect.EnemyElementResistanceDarkIncreased] = (t, v) => t.FoeDark += v,
            [BCardEffect.EnemyElementResistanceDarkDecreased] = (t, v) => t.FoeDark -= v,

            [BCardEffect.TargetAllHitRateIncreased] = (t, v) => t.HitRate += v,
            [BCardEffect.TargetAllHitRateDecreased] = (t, v) => t.HitRate -= v,
            [BCardEffect.TargetMeleeHitRateIncreased] = (t, v) => t.HitRateMelee += v,
            [BCardEffect.TargetMeleeHitRateDecreased] = (t, v) => t.HitRateMelee -= v,
            [BCardEffect.TargetRangedHitRateIncreased] = (t, v) => t.HitRateRanged += v,
            [BCardEffect.TargetRangedHitRateDecreased] = (t, v) => t.HitRateRanged -= v,

            [BCardEffect.DodgeAndDefencePercentDodgeIncreased] = (t, v) => t.Dodge += v,
            [BCardEffect.DodgeAndDefencePercentDodgeDecreased] = (t, v) => t.Dodge -= v,
            [BCardEffect.DodgeAndDefencePercentDodgingMeleeIncreased] = (t, v) => t.DodgeMelee += v,
            [BCardEffect.DodgeAndDefencePercentDodgingMeleeDecreased] = (t, v) => t.DodgeMelee -= v,
            [BCardEffect.DodgeAndDefencePercentDodgingRangedIncreased] = (t, v) => t.DodgeRanged += v,
            [BCardEffect.DodgeAndDefencePercentDodgingRangedDecreased] = (t, v) => t.DodgeRanged -= v,
            [BCardEffect.IncreaseDodge] = (t, v) => t.DodgePercent += v,
            [BCardEffect.DecreaseDodge] = (t, v) => t.DodgePercent -= v,
            [BCardEffect.IncreaseHitRate] = (t, v) => t.HitRatePercent += v,
            [BCardEffect.DodgeIncreasedPercent] = (t, v) => t.DodgePercent += v,
            [BCardEffect.HitRateIncreasedPercent] = (t, v) => t.HitRatePercent += v,
            [BCardEffect.IncreaseDodgeByMissingHp] = (t, v) => t.DodgeByMissingHp += v,
            [BCardEffect.DecreaseDodgeByMissingHp] = (t, v) => t.DodgeByMissingHp -= v,
            [BCardEffect.DecreaseHitRate] = (t, v) => t.HitRatePercent -= v,
            [BCardEffect.IncreaseConcentration] = (t, v) => t.HitRatePercent += v,
            [BCardEffect.DecreaseConcentration] = (t, v) => t.HitRatePercent -= v,
            [BCardEffect.DodgeAndDefencePercentDefenceIncreased] = (t, v) => t.DefencePercent += v,
            [BCardEffect.DodgeAndDefencePercentDefenceReduced] = (t, v) => t.DefencePercent -= v,
            [BCardEffect.CalculatingLevelMeleeDefenceIncreased] = (t, v) => t.DefenceMeleePercent += v,
            [BCardEffect.CalculatingLevelMeleeDefenceReduced] = (t, v) => t.DefenceMeleePercent -= v,
            [BCardEffect.CalculatingLevelRangedDefenceIncreased] = (t, v) => t.DefenceRangedPercent += v,
            [BCardEffect.CalculatingLevelRangedDefenceReduced] = (t, v) => t.DefenceRangedPercent -= v,
            [BCardEffect.CalculatingLevelMagicDefenceIncreased] = (t, v) => t.DefenceMagicPercent += v,
            [BCardEffect.CalculatingLevelMagicDefenceReduced] = (t, v) => t.DefenceMagicPercent -= v,

            [BCardEffect.ItemAttackIncreased] = (t, v) => t.DamageAll += v,
            [BCardEffect.IncreaseAllAttack] = (t, v) => t.DamageAll += v,
            [BCardEffect.DecreaseAllAttack] = (t, v) => t.DamageAll -= v,
            [BCardEffect.IncreaseMeleeAttack] = (t, v) => t.DamageMelee += v,
            [BCardEffect.DecreaseMeleeAttack] = (t, v) => t.DamageMelee -= v,
            [BCardEffect.IncreaseRangedAttack] = (t, v) => t.DamageRanged += v,
            [BCardEffect.DecreaseRangedAttack] = (t, v) => t.DamageRanged -= v,
            [BCardEffect.IncreaseMagicAttack] = (t, v) => t.DamageMagical += v,
            [BCardEffect.DecreaseMagicAttack] = (t, v) => t.DamageMagical -= v,

            // Types 3 and 9 subtype 5 count in upgrade levels, the same scale as a weapon's or an
            // armour's +N.
            [BCardEffect.AttackPowerAttackLevelIncreased] = (t, v) => t.AttackLevel += v,
            [BCardEffect.AttackPowerAttackLevelDecreased] = (t, v) => t.AttackLevel -= v,
            [BCardEffect.DefenceDefenceLevelIncreased] = (t, v) => t.DefenceLevel += v,
            [BCardEffect.DefenceDefenceLevelDecreased] = (t, v) => t.DefenceLevel -= v,
            [BCardEffect.ItemDefenceIncreased] = (t, v) => t.DefencePercent += v,

            [BCardEffect.RecoveryAndDamagePercentDecreaseSelfHp] = (t, v) => t.MaxHpPercentPerHit += v,

            [BCardEffect.MoraleMoraleIncreased] = (t, v) => t.Morale += v,
            [BCardEffect.MoraleMoraleDecreased] = (t, v) => t.Morale -= v,
            [BCardEffect.MoraleLockMorale] = (t, _) => t.MoraleLocked++,
            [BCardEffect.MoraleLockMoraleNegated] = (t, _) => t.MoraleLocked--,
            [BCardEffect.MoraleIgnoreEnemyMorale] = (t, _) => t.IgnoresEnemyMorale++,
            [BCardEffect.MoraleIgnoreEnemyMoraleNegated] = (t, _) => t.IgnoresEnemyMorale--,

            // Type 16. The file gives X1 and X2 the same sentence, so the second slot
            // carries no meaning of its own and both add - and in the data no skill
            // declares one with a negative value anyway.
            [BCardEffect.GuarantedDodgeRangedAttackAttackHitChance] = (t, v) => t.GuaranteedHit += v,
            [BCardEffect.StealBuffChanceSummonOnyxDragon] = (t, v) => t.OnyxDragon += v,
            [BCardEffect.AbsorbedSpiritResistForcedMovement] = (t, v) => t.ForcedMovementResistance += v,
            [BCardEffect.GuarantedDodgeRangedAttackAttackHitChanceNegated] = (t, v) => t.GuaranteedHit += v,
            [BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropability] = (t, v) => t.GuaranteedDodge += v,
            [BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropabilityNegated] = (t, v) => t.GuaranteedDodge += v,

            [BCardEffect.ElementAllIncreased] = (t, v) => t.ElementAll += v,
            [BCardEffect.ElementAllDecreased] = (t, v) => t.ElementAll -= v,
            [BCardEffect.ElementFireIncreased] = (t, v) => t.ElementFire += v,
            [BCardEffect.ElementFireDecreased] = (t, v) => t.ElementFire -= v,
            [BCardEffect.ElementWaterIncreased] = (t, v) => t.ElementWater += v,
            [BCardEffect.ElementWaterDecreased] = (t, v) => t.ElementWater -= v,
            [BCardEffect.ElementLightIncreased] = (t, v) => t.ElementLight += v,
            [BCardEffect.ElementLightDecreased] = (t, v) => t.ElementLight -= v,
            [BCardEffect.ElementDarkIncreased] = (t, v) => t.ElementDark += v,
            [BCardEffect.ElementDarkDecreased] = (t, v) => t.ElementDark -= v,
            [BCardEffect.IncreaseDamageFireIncreased] = (t, v) => t.ElementFire += v,
            [BCardEffect.IncreaseDamageFireDecreased] = (t, v) => t.ElementFire -= v,
            [BCardEffect.IncreaseDamageWaterIncreased] = (t, v) => t.ElementWater += v,
            [BCardEffect.IncreaseDamageWaterDecreased] = (t, v) => t.ElementWater -= v,
            [BCardEffect.IncreaseDamageLightIncreased] = (t, v) => t.ElementLight += v,
            [BCardEffect.IncreaseDamageLightDecreased] = (t, v) => t.ElementLight -= v,
            [BCardEffect.IncreaseDamageDarkIncreased] = (t, v) => t.ElementDark += v,
            [BCardEffect.IncreaseDamageDarkDecreased] = (t, v) => t.ElementDark -= v,

            [BCardEffect.ElementPercentageIncreaseAllElements] = (t, v) => t.ElementPercentAll += v,
            [BCardEffect.ElementPercentageDecreaseAllElements] = (t, v) => t.ElementPercentAll -= v,
            [BCardEffect.ElementPercentageIncreaseFireElement] = (t, v) => t.ElementPercentFire += v,
            [BCardEffect.ElementPercentageDecreaseFireElement] = (t, v) => t.ElementPercentFire -= v,
            [BCardEffect.ElementPercentageIncreaseWaterElement] = (t, v) => t.ElementPercentWater += v,
            [BCardEffect.ElementPercentageDecreaseWaterElement] = (t, v) => t.ElementPercentWater -= v,
            [BCardEffect.ElementPercentageIncreaseLightElement] = (t, v) => t.ElementPercentLight += v,
            [BCardEffect.ElementPercentageDecreaseLightElement] = (t, v) => t.ElementPercentLight -= v,
            [BCardEffect.ElementPercentageIncreaseShadowElement] = (t, v) => t.ElementPercentDark += v,
            [BCardEffect.ElementPercentageDecreaseShadowElement] = (t, v) => t.ElementPercentDark -= v,

            [BCardEffect.TargetDamageToMonstersIncreased] = (t, v) => t.MonsterDamage += v,
            [BCardEffect.IncreaseDamageToMonsters] = (t, v) => t.MonsterDamage += v,
            [BCardEffect.DecreaseDamageToMonsters] = (t, v) => t.MonsterDamage -= v,

            // Type 96, "the equipped fairy's element": the fairy's rate is the character's
            // element rate, so it lands there whatever element the fairy has.
            [BCardEffect.IncreaseFairyElement] = (t, v) => t.FairyElement += v,
            [BCardEffect.HideBarrelSkillDamageByDistanceIncreased] = (t, v) => t.DamagePerCell += v,
            [BCardEffect.DecreaseFairyElement] = (t, v) => t.FairyElement -= v,

            // Type 13, the defender's side of the elemental exchange. Not to be confused
            // with type 7 above, which is the attacker's element rate: these four are read
            // in ComputeElementalDamage as a percentage taken off the incoming elemental
            // damage.
            [BCardEffect.ElementResistanceAllIncreased] = (t, v) => t.ResistAll += v,
            [BCardEffect.ElementResistanceAllDecreased] = (t, v) => t.ResistAll -= v,
            [BCardEffect.ElementResistanceFireIncreased] = (t, v) => t.ResistFire += v,
            [BCardEffect.ElementResistanceFireDecreased] = (t, v) => t.ResistFire -= v,
            [BCardEffect.ElementResistanceWaterIncreased] = (t, v) => t.ResistWater += v,
            [BCardEffect.ElementResistanceWaterDecreased] = (t, v) => t.ResistWater -= v,
            [BCardEffect.ElementResistanceLightIncreased] = (t, v) => t.ResistLight += v,
            [BCardEffect.ElementResistanceLightDecreased] = (t, v) => t.ResistLight -= v,
            [BCardEffect.ElementResistanceDarkIncreased] = (t, v) => t.ResistDark += v,
            [BCardEffect.ElementResistanceDarkDecreased] = (t, v) => t.ResistDark -= v,

            // Type 94 states the same resistances with a percent sign; a resistance is already a
            // percentage taken off the elemental damage, so the points add up with type 13.
            [BCardEffect.ElementResistancePercentageIncreaseAllElementsRes] = (t, v) => t.ResistAll += v,
            [BCardEffect.ElementResistancePercentageDecreaseAllElementsRes] = (t, v) => t.ResistAll -= v,
            [BCardEffect.ElementResistancePercentageIncreaseFireRes] = (t, v) => t.ResistFire += v,
            [BCardEffect.ElementResistancePercentageDecreaseFireRes] = (t, v) => t.ResistFire -= v,
            [BCardEffect.ElementResistancePercentageIncreaseWaterRes] = (t, v) => t.ResistWater += v,
            [BCardEffect.ElementResistancePercentageDecreaseWaterRes] = (t, v) => t.ResistWater -= v,
            [BCardEffect.ElementResistancePercentageIncreaseLightRes] = (t, v) => t.ResistLight += v,
            [BCardEffect.ElementResistancePercentageDecreaseLightRes] = (t, v) => t.ResistLight -= v,
            [BCardEffect.ElementResistancePercentageIncreaseDarkRes] = (t, v) => t.ResistDark += v,
            [BCardEffect.ElementResistancePercentageDecreaseDarkRes] = (t, v) => t.ResistDark -= v,
        }.ToFrozenDictionary();

    // Worn pieces fold in the same pass as the buffs: two passes would apply each percentage to a
    // different base.
    private static IEnumerable<IReadOnlyList<BCardDto>> CardSources(
        IReadOnlyCollection<BuffInstance> buffs, IReadOnlyList<BCardDto> equipment, IReadOnlyList<BCardDto> passives)
    {
        foreach (var buff in buffs)
        {
            yield return buff.BCards;
        }

        yield return equipment;
        yield return passives;
    }

    // A skill's own critical cards count for its own hit, on top of what its caster carries.
    public static CombatStats WithSkillBonuses(CombatStats stats, SkillInfo skill)
    {
        var totals = new CardTotals { CritInflictedOverride = stats.CriticalChanceOverride };
        foreach (var card in skill.BCards.Concat(skill.ChargeBCards ?? []))
        {
            if (SkillCriticalEffects.Contains(card.Effect()))
            {
                CardEffects[card.Effect()](totals, ScaleByLevel(card, stats.Level));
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
        };
    }

    private static readonly FrozenSet<BCardEffect> SkillCriticalEffects = new[]
    {
        BCardEffect.CriticalInflictingIncreased,
        BCardEffect.CriticalInflictingReduced,
        BCardEffect.CriticalDamageIncreased,
        BCardEffect.CriticalDamageIncreasedInflictingReduced,
        BCardEffect.SpecialCriticalAlwaysInflict,
        BCardEffect.SpecialCriticalNeverInflict,
        BCardEffect.SpecialCriticalInflictingChancePercent,
    }.ToFrozenSet();

    public static int ScaleByLevel(BCardDto card, int level)
    {
        // IsLevelScaled + IsLevelDivided together means "first/level",
        // IsLevelScaled alone means "first * level". Default path uses FirstData as-is.
        if (!card.IsLevelScaled) return card.FirstData;
        if (card.IsLevelDivided) return card.FirstData == 0 ? 0 : Math.Max(1, level / Math.Max(1, card.FirstData));
        return card.FirstData * Math.Max(1, level);
    }
}
