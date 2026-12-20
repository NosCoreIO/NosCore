//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using System;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Shared.Enumerations;
using NosCore.Algorithm.SpPerfectionService;

namespace NosCore.GameObject.Services.EquipmentService;

// Main weapon feeds melee, secondary feeds range, the rest feed defences and resistances. The
// specialist card counts only while the character is transformed into it.
//
// Each stat is summed from both the model and the instance: the model carries the base, the
// instance carries what upgrade and rarity changed.
public sealed class EquipmentStatsService(
    BattleService.ICardCatalog cardCatalog,
    IDao<EquipmentOptionDto, Guid> equipmentOptionDao,
    SpecialistCardService.ISpecialistCardService specialistCardService,
    ISpPerfectionService spPerfectionService)
    : IEquipmentStatsService, ISingletonService
{
    private static readonly EquipmentType[] Slots = Enum.GetValues<EquipmentType>();

    public EquipmentStats Resolve(IAliveEntity entity)
    {
        if (entity is not PlayerComponentBundle character)
        {
            return EquipmentStats.None;
        }

        var inventory = character.InventoryService;
        if (inventory == null)
        {
            return EquipmentStats.None;
        }

        var stats = EquipmentStats.None;
        var worn = inventory.LoadWornBySlot() ?? [];

        // The effects are gathered along the way and handed over whole: the fold by type and
        // subtype already exists in BattleStatsProvider, and a second copy would drift from it.
        var bcards = new List<BCardDto>();
        var raceDamage = new List<RaceDamage>();
        var debuffResistances = new List<DebuffFamilyResistance>();

        var main = Worn(worn, EquipmentType.MainWeapon);
        if (main != null)
        {
            stats = stats with
            {
                MinHit = stats.MinHit + Sum(main.DamageMinimum, main.Item?.DamageMinimum),
                MaxHit = stats.MaxHit + Sum(main.DamageMaximum, main.Item?.DamageMaximum),
                HitRate = stats.HitRate + Sum(main.HitRate, main.Item?.HitRate),
                CriticalChance = stats.CriticalChance + Sum(main.CriticalLuckRate, main.Item?.CriticalLuckRate),
                CriticalRate = stats.CriticalRate + Sum(main.CriticalRate, main.Item?.CriticalRate),
                MainWeaponUpgrade = main.Upgrade,
            };
        }

        var secondary = Worn(worn, EquipmentType.SecondaryWeapon);
        if (secondary != null)
        {
            stats = stats with
            {
                MinDistance = stats.MinDistance + Sum(secondary.DamageMinimum, secondary.Item?.DamageMinimum),
                MaxDistance = stats.MaxDistance + Sum(secondary.DamageMaximum, secondary.Item?.DamageMaximum),
                DistanceRate = stats.DistanceRate + Sum(secondary.HitRate, secondary.Item?.HitRate),
                DistanceCriticalChance = stats.DistanceCriticalChance
                    + Sum(secondary.CriticalLuckRate, secondary.Item?.CriticalLuckRate),
                DistanceCriticalRate = stats.DistanceCriticalRate
                    + Sum(secondary.CriticalRate, secondary.Item?.CriticalRate),
                SecondaryWeaponUpgrade = secondary.Upgrade,
            };
        }

        var armour = Worn(worn, EquipmentType.Armor);
        if (armour != null)
        {
            stats = stats with
            {
                CloseDefence = stats.CloseDefence + Sum(armour.CloseDefence, armour.Item?.CloseDefence),
                DistanceDefence = stats.DistanceDefence + Sum(armour.DistanceDefence, armour.Item?.DistanceDefence),
                MagicDefence = stats.MagicDefence + Sum(armour.MagicDefence, armour.Item?.MagicDefence),
                DefenceDodge = stats.DefenceDodge + Sum(armour.DefenceDodge, armour.Item?.DefenceDodge),
                DistanceDefenceDodge = stats.DistanceDefenceDodge
                    + Sum(armour.DistanceDefenceDodge, armour.Item?.DistanceDefenceDodge),
                ArmourUpgrade = armour.Upgrade,
            };
        }

        var fairy = Worn(worn, EquipmentType.Fairy);
        if (fairy != null)
        {
            stats = stats with
            {
                ElementRate = stats.ElementRate + Sum(fairy.ElementRate, fairy.Item?.ElementRate),
                Element = fairy.Item?.Element ?? ElementType.Neutral,
                FairyWorn = true,
            };
        }

        if (character.UseSp
            && Piece(worn, EquipmentType.Sp) is SpecialistInstance specialist)
        {
            stats = AddSpecialist(stats, specialist, SpecialistLevelBoost(character, worn));
        }

        foreach (var slot in Slots)
        {
            var piece = Worn(worn, slot);
            if (piece?.Item == null)
            {
                continue;
            }

            // Effects, HP and MP come off every piece including the weapons and armour handled
            // above; only the flat stats below skip them, having already been counted.
            bcards.AddRange(cardCatalog.GetItemBCards(piece.ItemVNum));
            if (piece.Item.EquipmentSlot is EquipmentType.Necklace or EquipmentType.Ring or EquipmentType.Bracelet)
            {
                var options = Options(piece);
                bcards.AddRange(options.Select(CellonBCard).OfType<BCardDto>());
                stats = stats with
                {
                    MpConsumptionDecrease = stats.MpConsumptionDecrease
                        + options.Where(o => o.Cellon() == CellonType.MpConsumption).Sum(o => o.Value),
                };
            }
            else if (piece.Item.EquipmentSlot is EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon)
            {
                var options = Options(piece);
                bcards.AddRange(options.Select(WeaponShellBCard).OfType<BCardDto>());
                raceDamage.AddRange(options.SelectMany(WeaponShellRaceDamage));
                bcards.AddRange(options.Select(WeaponShellHitCard).OfType<BCardDto>());
                stats = stats with
                {
                    MpConsumptionDecrease = stats.MpConsumptionDecrease
                        + options.Where(o => o.WeaponShell() == WeaponShellOptionType.ReducedMpConsumption).Sum(o => o.Value),
                    MapBossDamagePercent = stats.MapBossDamagePercent
                        + options.Where(o => o.WeaponShell() == WeaponShellOptionType.IncreasedDamageToMapBosses).Sum(o => o.Value),
                    PvpShell = AddPvpShell(stats.PvpShell, options),
                    KillRecovery = AddKillRecovery(stats.KillRecovery, options),
                    UninterruptedCasting = stats.UninterruptedCasting
                        || options.Any(o => o.WeaponShell() == WeaponShellOptionType.UndisturbedWhenCasting),
                };
            }
            else if (piece.Item.EquipmentSlot is EquipmentType.Armor)
            {
                var options = Options(piece);
                bcards.AddRange(options.Select(ArmorShellBCard).OfType<BCardDto>());
                debuffResistances.AddRange(options.Select(ArmorShellDebuffResistance).OfType<DebuffFamilyResistance>());
                stats = stats with
                {
                    PvpShell = AddPvpArmourShell(stats.PvpShell, options),
                    DignityLossReduction = stats.DignityLossReduction
                        + options.Where(o => o.ArmorShell() == ArmorShellOptionType.ReducedDignityLoss).Sum(o => o.Value),
                    RestingHpRecovery = stats.RestingHpRecovery
                        + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedHpRecoveryWhileResting).Sum(o => o.Value),
                    RestingMpRecovery = stats.RestingMpRecovery
                        + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedMpRecoveryWhileResting).Sum(o => o.Value),
                    FoodRecoveryPercent = stats.FoodRecoveryPercent
                        + options.Where(o => o.ArmorShell() == ArmorShellOptionType.IncreasedItemRecovery).Sum(o => o.Value),
                };
            }

            stats = stats with
            {
                Hp = stats.Hp + piece.Item.Hp,
                Mp = stats.Mp + piece.Item.Mp,
            };

            var equipmentSlot = piece.Item.EquipmentSlot;
            if (equipmentSlot is EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon
                or EquipmentType.Armor or EquipmentType.Sp or EquipmentType.Fairy)
            {
                continue;
            }

            stats = stats with
            {
                CloseDefence = stats.CloseDefence + Sum(piece.CloseDefence, piece.Item.CloseDefence),
                DistanceDefence = stats.DistanceDefence + Sum(piece.DistanceDefence, piece.Item.DistanceDefence),
                MagicDefence = stats.MagicDefence + Sum(piece.MagicDefence, piece.Item.MagicDefence),
                DefenceDodge = stats.DefenceDodge + Sum(piece.DefenceDodge, piece.Item.DefenceDodge),
                DistanceDefenceDodge = stats.DistanceDefenceDodge
                    + Sum(piece.DistanceDefenceDodge, piece.Item.DistanceDefenceDodge),
                FireResistance = stats.FireResistance + Sum(piece.FireResistance, piece.Item.FireResistance),
                WaterResistance = stats.WaterResistance + Sum(piece.WaterResistance, piece.Item.WaterResistance),
                LightResistance = stats.LightResistance + Sum(piece.LightResistance, piece.Item.LightResistance),
                DarkResistance = stats.DarkResistance + Sum(piece.DarkResistance, piece.Item.DarkResistance),
            };
        }

        if (character.Titles.FirstOrDefault(t => t.Active) is { } title)
        {
            bcards.AddRange(cardCatalog.GetItemBCards(title.TitleType));
        }

        // Array.Empty so "nothing worn" compares equal to EquipmentStats.None.
        return stats with
        {
            BCards = bcards.Count == 0 ? System.Array.Empty<BCardDto>() : bcards,
            RaceDamage = raceDamage.Count == 0 ? null : raceDamage,
            DebuffFamilyResistances = debuffResistances.Count == 0 ? null : debuffResistances,
        };
    }

    // The card adds to both the melee and the ranged profile, since a transformed character
    // attacks with the card's skills whatever the weapon.
    private EquipmentStats AddSpecialist(EquipmentStats stats, SpecialistInstance specialist, SpecialistLevelBoost boost)
    {
        var item = specialist.Item;
        var points = specialistCardService.GetBonus(specialist, boost);
        var perfectionAttack = spPerfectionService.GetAttackBonus(specialist.SpDamage);
        var perfectionDefence = spPerfectionService.GetDefenceBonus(specialist.SpDefence);
        var perfectionHpMp = spPerfectionService.GetHpMpBonus(specialist.SpHp);
        var minHit = Sum(specialist.DamageMinimum, item?.DamageMinimum) + points.Damage + perfectionAttack;
        var maxHit = Sum(specialist.DamageMaximum, item?.DamageMaximum) + points.Damage + perfectionAttack;
        var hitRate = Sum(specialist.HitRate, item?.HitRate) + points.HitRate;
        var criticalChance = Sum(specialist.CriticalLuckRate, item?.CriticalLuckRate) + points.CriticalChance;
        var criticalRate = Sum(specialist.CriticalRate, item?.CriticalRate) + points.CriticalRate;
        return stats with
        {
            MinHit = stats.MinHit + minHit,
            MaxHit = stats.MaxHit + maxHit,
            HitRate = stats.HitRate + hitRate,
            CriticalChance = stats.CriticalChance + criticalChance,
            CriticalRate = stats.CriticalRate + criticalRate,
            MinDistance = stats.MinDistance + minHit,
            MaxDistance = stats.MaxDistance + maxHit,
            DistanceRate = stats.DistanceRate + hitRate,
            DistanceCriticalChance = stats.DistanceCriticalChance + criticalChance,
            DistanceCriticalRate = stats.DistanceCriticalRate + criticalRate,
            CloseDefence = stats.CloseDefence + Sum(specialist.CloseDefence, item?.CloseDefence) + points.Defence
                + perfectionDefence,
            DistanceDefence = stats.DistanceDefence + Sum(specialist.DistanceDefence, item?.DistanceDefence)
                + points.Defence + perfectionDefence,
            MagicDefence = stats.MagicDefence + Sum(specialist.MagicDefence, item?.MagicDefence)
                + points.Defence + points.MagicDefence + perfectionDefence,
            DefenceDodge = stats.DefenceDodge + Sum(specialist.DefenceDodge, item?.DefenceDodge) + points.Dodge,
            DistanceDefenceDodge = stats.DistanceDefenceDodge
                + Sum(specialist.DistanceDefenceDodge, item?.DistanceDefenceDodge) + points.Dodge,
            FireResistance = stats.FireResistance + Sum(specialist.FireResistance, item?.FireResistance)
                + specialist.SpFire + points.Resistance,
            WaterResistance = stats.WaterResistance + Sum(specialist.WaterResistance, item?.WaterResistance)
                + specialist.SpWater + points.Resistance,
            LightResistance = stats.LightResistance + Sum(specialist.LightResistance, item?.LightResistance)
                + specialist.SpLight + points.Resistance,
            DarkResistance = stats.DarkResistance + Sum(specialist.DarkResistance, item?.DarkResistance)
                + specialist.SpDark + points.Resistance,
            SpecialistElementRate = stats.SpecialistElementRate
                + Sum(specialist.ElementRate, item?.ElementRate) + specialist.SpElement + points.ElementRate,
            Hp = stats.Hp + points.Hp + perfectionHpMp,
            Mp = stats.Mp + points.Mp + perfectionHpMp,
            SpecialistHpMpPercent = points.HpMpPercent,
        };
    }

    // Weapon shells and the effects of any worn piece both raise the card's skill points.
    public SpecialistLevelBoost SpecialistLevelBoost(PlayerComponentBundle character) =>
        SpecialistLevelBoost(character, character.InventoryService?.LoadWornBySlot() ?? []);

    private SpecialistLevelBoost SpecialistLevelBoost(PlayerComponentBundle character, InventoryItemInstance?[] worn)
    {
        IReadOnlyList<BCardDto> titleBCards = character.Titles.FirstOrDefault(t => t.Active) is { } title
            ? cardCatalog.GetItemBCards(title.TitleType)
            : [];
        var options = new[] { Worn(worn, EquipmentType.MainWeapon), Worn(worn, EquipmentType.SecondaryWeapon) }
            .OfType<WearableInstance>().SelectMany(Options).ToList();
        int Sum(WeaponShellOptionType type) =>
            options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        var all = Sum(WeaponShellOptionType.IncreasedSlAll);

        var effects = Slots
            .Select(slot => Piece(worn, slot))
            .OfType<IItemInstance>()
            .SelectMany(piece => cardCatalog.GetItemBCards(piece.ItemVNum))
            .Concat(titleBCards)
            .ToList();
        int Points(BCardEffect increase, BCardEffect decrease) =>
            effects.Where(b => b.Effect() == increase).Sum(b => b.FirstData)
            - effects.Where(b => b.Effect() == decrease).Sum(b => b.FirstData);

        all += effects.Where(b => b.Effect() == BCardEffect.SpCardUpgradeAllSpecialistPointsIncreased).Sum(b => b.FirstData);
        return new SpecialistLevelBoost(
            Sum(WeaponShellOptionType.IncreasedSlDamage) + all
                + Points(BCardEffect.IncreaseSLDamage, BCardEffect.DecreaseSLDamage),
            Sum(WeaponShellOptionType.IncreasedSlDefence) + all
                + Points(BCardEffect.IncreaseSLDefence, BCardEffect.DecreaseSLDefence),
            Sum(WeaponShellOptionType.IncreasedSlElement) + all
                + Points(BCardEffect.IncreaseSLElement, BCardEffect.DecreaseSLElement),
            Sum(WeaponShellOptionType.IncreasedSlEnergy) + all
                + Points(BCardEffect.IncreaseSLHp, BCardEffect.DecreaseSLHp));
    }

    // Cellons on jewellery and shells on weapons and armour share one store of options per instance.
    private List<EquipmentOptionDto> Options(WearableInstance piece) =>
        piece.EquipmentOptions ??= equipmentOptionDao.Where(o => o.WearableInstanceId == piece.Id)?.ToList() ?? [];

    // MP consumption has no effect card: it is read straight off the gear when a skill is paid for.
    private static BCardDto? CellonBCard(EquipmentOptionDto option) => OptionBCard(option, option.Cellon() switch
    {
        CellonType.Hp => BCardEffect.MaxHpmpMaximumHpIncreased,
        CellonType.Mp => BCardEffect.MaxHpmpMaximumMpIncreased,
        CellonType.HpRecovery => BCardEffect.RecoveryHpRecoveryIncreased,
        CellonType.MpRecovery => BCardEffect.RecoveryMpRecoveryIncreased,
        CellonType.CriticalDamageDecrease => BCardEffect.CriticalDamageFromCriticalDecreased,
        _ => null,
    });

    // The SL options raise the specialist card and the race options go to RaceDamage instead.
    // The debuff options carry a card as well as a chance, so WeaponShellHitCard builds them.
    private static BCardDto? WeaponShellBCard(EquipmentOptionDto option) => OptionBCard(option, option.WeaponShell() switch
    {
        WeaponShellOptionType.EnhancedDamage => BCardEffect.AttackPowerAllAttacksIncreased,
        WeaponShellOptionType.IncreasedDamage => BCardEffect.DamageDamageIncreased,
        WeaponShellOptionType.IncreasedCriticalChance => BCardEffect.CriticalInflictingIncreased,
        WeaponShellOptionType.IncreasedCriticalDamage => BCardEffect.CriticalDamageIncreased,
        WeaponShellOptionType.IncreasedFireElement => BCardEffect.ElementFireIncreased,
        WeaponShellOptionType.IncreasedWaterElement => BCardEffect.ElementWaterIncreased,
        WeaponShellOptionType.IncreasedLightElement => BCardEffect.ElementLightIncreased,
        WeaponShellOptionType.IncreasedShadowElement => BCardEffect.ElementDarkIncreased,
        WeaponShellOptionType.IncreasedAllElements => BCardEffect.ElementAllIncreased,
        WeaponShellOptionType.IncreasedGold => BCardEffect.ItemIncreaseEarnedGold,
        WeaponShellOptionType.IncreasedCombatExperience => BCardEffect.ItemExpIncreased,
        WeaponShellOptionType.IncreasedJobExperience => BCardEffect.IncreaseJXpGain,
        WeaponShellOptionType.PvpIncreasedDamage => BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp,
        _ => null,
    });

    // The PvP damage option is a plain PvP attack bonus and goes through WeaponShellBCard.
    private static PvpShellStats AddPvpShell(PvpShellStats pvp, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(WeaponShellOptionType type) => options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        bool Has(WeaponShellOptionType type) => options.Any(o => o.WeaponShell() == type);
        var all = Sum(WeaponShellOptionType.PvpReducedEnemyAllResistances);
        return pvp with
        {
            EnemyDefenceReduction = pvp.EnemyDefenceReduction + Sum(WeaponShellOptionType.PvpReducedEnemyDefence),
            EnemyFireResistance = pvp.EnemyFireResistance - Sum(WeaponShellOptionType.PvpReducedEnemyFireResistance) - all,
            EnemyWaterResistance = pvp.EnemyWaterResistance - Sum(WeaponShellOptionType.PvpReducedEnemyWaterResistance) - all,
            EnemyLightResistance = pvp.EnemyLightResistance - Sum(WeaponShellOptionType.PvpReducedEnemyLightResistance) - all,
            EnemyDarkResistance = pvp.EnemyDarkResistance - Sum(WeaponShellOptionType.PvpReducedEnemyShadowResistance) - all,
            AlwaysHits = pvp.AlwaysHits || Has(WeaponShellOptionType.PvpAlwaysHit),
            MpDrain = pvp.MpDrain + Sum(WeaponShellOptionType.PvpDrainMp),
            IgnoresFireResistance = pvp.IgnoresFireResistance || Has(WeaponShellOptionType.PvpIgnoreFireResistance),
            IgnoresWaterResistance = pvp.IgnoresWaterResistance || Has(WeaponShellOptionType.PvpIgnoreWaterResistance),
            IgnoresLightResistance = pvp.IgnoresLightResistance || Has(WeaponShellOptionType.PvpIgnoreLightResistance),
            IgnoresDarkResistance = pvp.IgnoresDarkResistance || Has(WeaponShellOptionType.PvpIgnoreShadowResistance),
            OccasionalDamagePercent = pvp.OccasionalDamagePercent + Sum(WeaponShellOptionType.PvpDamageAtFifteenPercent),
        };
    }

    private static KillRecovery AddKillRecovery(KillRecovery recovery, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(WeaponShellOptionType type) => options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        return recovery with
        {
            Hp = recovery.Hp + Sum(WeaponShellOptionType.HpRecoveryPerKill),
            Mp = recovery.Mp + Sum(WeaponShellOptionType.MpRecoveryPerKill),
            SpPoints = recovery.SpPoints + Sum(WeaponShellOptionType.SpRecoveryPerKill),
        };
    }

    private static PvpShellStats AddPvpArmourShell(PvpShellStats pvp, IReadOnlyCollection<EquipmentOptionDto> options)
    {
        int Sum(ArmorShellOptionType type) => options.Where(o => o.ArmorShell() == type).Sum(o => o.Value);
        var all = Sum(ArmorShellOptionType.PvpDodgeAll);
        return pvp with
        {
            DefenceIncrease = pvp.DefenceIncrease + Sum(ArmorShellOptionType.PvpIncreasedOverallDefence),
            MeleeDodgeChance = pvp.MeleeDodgeChance + Sum(ArmorShellOptionType.PvpDodgeMelee) + all,
            RangedDodgeChance = pvp.RangedDodgeChance + Sum(ArmorShellOptionType.PvpDodgeRanged) + all,
            MagicDodgeChance = pvp.MagicDodgeChance + Sum(ArmorShellOptionType.PvpDodgeMagic) + all,
            ProtectedFromManaDrain = pvp.ProtectedFromManaDrain
                || options.Any(o => o.ArmorShell() == ArmorShellOptionType.PvpProtectionAgainstManaDamage),
        };
    }

    // The levelled groups split plants, animals and monsters by RaceType; the other options name a
    // whole group. Vampires are counted as undead because they share its group.
    private static IEnumerable<RaceDamage> WeaponShellRaceDamage(EquipmentOptionDto option)
    {
        IEnumerable<RaceDamage> Levelled(MonsterRaceType type) =>
        [
            new(MonsterRace.LowLevel, (byte)type, option.Value),
            new(MonsterRace.HighLevel, (byte)type, option.Value),
        ];

        return option.WeaponShell() switch
        {
            WeaponShellOptionType.IncreasedDamageToPlants => Levelled(MonsterRaceType.Plant),
            WeaponShellOptionType.IncreasedDamageToAnimals => Levelled(MonsterRaceType.Animal),
            WeaponShellOptionType.IncreasedDamageToMonsters => Levelled(MonsterRaceType.Monster),
            WeaponShellOptionType.IncreasedDamageToUndead => [new(MonsterRace.Undead, null, option.Value)],
            WeaponShellOptionType.IncreasedDamageToSmallAnimals => [new(MonsterRace.Furry, null, option.Value)],
            _ => [],
        };
    }

    // The equipment family of each debuff: Minor Bleeding, Bleeding and Heavy Bleeding are cards
    // 189 to 191, Blackout and Deadly Blackout 196 and 197, Freeze 200.
    private static BCardDto? WeaponShellHitCard(EquipmentOptionDto option)
    {
        short? card = option.WeaponShell() switch
        {
            WeaponShellOptionType.MinorBleeding => 189,
            WeaponShellOptionType.Bleeding => 190,
            WeaponShellOptionType.HeavyBleeding => 191,
            WeaponShellOptionType.Blackout => 196,
            WeaponShellOptionType.DeadlyBlackout => 197,
            WeaponShellOptionType.Freeze => 200,
            _ => null,
        };
        return card is { } id
            ? new BCardDto
            {
                Type = BCardEffect.ChanceCausingXBuffOnEnemyOnAttack.Type(),
                SubType = BCardEffect.ChanceCausingXBuffOnEnemyOnAttack.SubType(),
                FirstData = option.Value,
                SecondData = id,
            }
            : null;
    }

    // Bleeding is card group 0 (monster skills) and 122 (the weapon shells' bleedings), blackout 4
    // and 124, freeze 125; the group level runs from the slight form to the deadly one. The options
    // that stop at a named form stop at its level: Minor Bleeding 1, Bleeding 2, Blackout and
    // Freeze 2.
    private static readonly short[] BleedingGroups = [0, 122];
    private static readonly short[] BlackoutGroups = [4, 124];
    private static readonly short[] FreezeGroups = [125];

    private static DebuffFamilyResistance? ArmorShellDebuffResistance(EquipmentOptionDto option)
    {
        (short[] Groups, byte MaxLevel)? family = option.ArmorShell() switch
        {
            ArmorShellOptionType.ReducedMinorBleeding => (BleedingGroups, 1),
            ArmorShellOptionType.ReducedBleeding => (BleedingGroups, 2),
            ArmorShellOptionType.ReducedAllBleeding => (BleedingGroups, byte.MaxValue),
            ArmorShellOptionType.ReducedBlackout => (BlackoutGroups, 2),
            ArmorShellOptionType.ReducedAllBlackouts => (BlackoutGroups, byte.MaxValue),
            ArmorShellOptionType.ReducedFreeze => (FreezeGroups, 2),
            _ => null,
        };
        return family is { } f ? new DebuffFamilyResistance(f.Groups, f.MaxLevel, option.Value) : null;
    }

    private static BCardDto? ArmorShellBCard(EquipmentOptionDto option) => OptionBCard(option, option.ArmorShell() switch
    {
        ArmorShellOptionType.EnhancedMeleeDefence => BCardEffect.DefenceMeleeIncreased,
        ArmorShellOptionType.EnhancedRangedDefence => BCardEffect.DefenceRangedIncreased,
        ArmorShellOptionType.EnhancedMagicDefence => BCardEffect.DefenceMagicalIncreased,
        ArmorShellOptionType.IncreasedOverallDefence => BCardEffect.DodgeAndDefencePercentDefenceIncreased,
        ArmorShellOptionType.ReducedCriticalChanceReceived => BCardEffect.CriticalReceivingDecreased,
        ArmorShellOptionType.IncreasedFireResistance => BCardEffect.ElementResistanceFireIncreased,
        ArmorShellOptionType.IncreasedWaterResistance => BCardEffect.ElementResistanceWaterIncreased,
        ArmorShellOptionType.IncreasedLightResistance => BCardEffect.ElementResistanceLightIncreased,
        ArmorShellOptionType.IncreasedShadowResistance => BCardEffect.ElementResistanceDarkIncreased,
        ArmorShellOptionType.IncreasedAllResistances => BCardEffect.ElementResistanceAllIncreased,
        ArmorShellOptionType.IncreasedNaturalHpRecovery => BCardEffect.RecoveryHpRecoveryIncreased,
        ArmorShellOptionType.IncreasedNaturalMpRecovery => BCardEffect.RecoveryMpRecoveryIncreased,
        ArmorShellOptionType.ReducedProductionPointConsumption => BCardEffect.DecreaseProductionPointConsume,
        _ => null,
    });

    private static BCardDto? OptionBCard(EquipmentOptionDto option, BCardEffect? effect) =>
        effect is { } e
            ? new BCardDto { Type = e.Type(), SubType = e.SubType(), FirstData = option.Value }
            : null;

    // The equipment slot is the index in the pocket, which is why a weapon in the bag does
    // not count.
    private static IItemInstance? Piece(InventoryItemInstance?[] worn, EquipmentType slot) =>
        (int)slot < worn.Length ? worn[(int)slot]?.ItemInstance : null;

    private static WearableInstance? Worn(InventoryItemInstance?[] worn, EquipmentType slot) =>
        Piece(worn, slot) as WearableInstance;

    private static int Sum(short? instanceValue, short? itemValue) =>
        (instanceValue ?? 0) + (itemValue ?? 0);

    private static int Sum(byte? instanceValue, byte? itemValue) =>
        (instanceValue ?? 0) + (itemValue ?? 0);

    private static int Sum(short? instanceValue, short itemValue) =>
        (instanceValue ?? 0) + itemValue;

    private static int Sum(byte? instanceValue, byte itemValue) =>
        (instanceValue ?? 0) + itemValue;
}
