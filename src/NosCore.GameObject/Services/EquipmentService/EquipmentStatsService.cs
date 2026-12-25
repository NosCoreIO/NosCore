//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using System;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.RuneService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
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
    IEquipmentSetCatalog equipmentSets,
    SpecialistCardService.ISpecialistCardService specialistCardService,
    ISpPerfectionService spPerfectionService,
    IRuneEffectService runeEffects,
    IShellUpgradeOptionService shellUpgradeOptions)
    : IEquipmentStatsService, ISingletonService
{
    private static readonly EquipmentType[] Slots = Enum.GetValues<EquipmentType>();

    public EquipmentStats Resolve(IAliveEntity entity)
    {
        if (entity is not PlayerComponentBundle character)
        {
            return EquipmentStats.None;
        }

        var inventory = character.Inventory;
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
            var close = Sum(armour.CloseDefence, armour.Item?.CloseDefence);
            var distance = Sum(armour.DistanceDefence, armour.Item?.DistanceDefence);
            var magic = Sum(armour.MagicDefence, armour.Item?.MagicDefence);
            stats = stats with
            {
                CloseDefence = stats.CloseDefence + close,
                DistanceDefence = stats.DistanceDefence + distance,
                MagicDefence = stats.MagicDefence + magic,
                ArmourCloseDefence = close,
                ArmourDistanceDefence = distance,
                ArmourMagicDefence = magic,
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
            bcards.AddRange(runeEffects.GetEffects(piece));
            var options = shellUpgradeOptions.GetRaisedOptions(piece);
            stats = piece.Item.EquipmentSlot switch
            {
                EquipmentType.Necklace or EquipmentType.Ring or EquipmentType.Bracelet =>
                    CellonOptions.Add(stats, options, bcards),
                EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon =>
                    WeaponShellOptions.Add(stats, options, bcards, raceDamage, cardCatalog),
                EquipmentType.Armor => ArmorShellOptions.Add(stats, options, bcards, debuffResistances),
                EquipmentType.Fairy when !piece.IsBoundToAnother(character.CharacterId) => FairyOptions.Add(stats, options, bcards),
                _ => stats,
            };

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

        var sets = equipmentSets.GetWornSets(worn).ToList();
        bcards.AddRange(sets.SelectMany(s => s.BCards));

        if (character.Titles.FirstOrDefault(t => t.Active) is { } title)
        {
            bcards.AddRange(cardCatalog.GetItemBCards(title.TitleType));
        }

        // Array.Empty so "nothing worn" compares equal to EquipmentStats.None.
        return stats with
        {
            BCards = bcards.Count == 0 ? System.Array.Empty<BCardDto>() : bcards,
            RaceDamage = raceDamage.Count == 0 ? null : raceDamage,
            Sets = sets.Count == 0 ? null : sets.Select(s => s.Set).ToList(),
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
        SpecialistLevelBoost(character, character.Inventory?.LoadWornBySlot() ?? []);

    private SpecialistLevelBoost SpecialistLevelBoost(PlayerComponentBundle character, InventoryItemInstance?[] worn)
    {
        IReadOnlyList<BCardDto> titleBCards = character.Titles.FirstOrDefault(t => t.Active) is { } title
            ? cardCatalog.GetItemBCards(title.TitleType)
            : [];
        var options = new[] { Worn(worn, EquipmentType.MainWeapon), Worn(worn, EquipmentType.SecondaryWeapon) }
            .OfType<WearableInstance>().SelectMany(shellUpgradeOptions.GetRaisedOptions).ToList();
        int Sum(WeaponShellOptionType type) =>
            options.Where(o => o.WeaponShell() == type).Sum(o => o.Value);
        var all = Sum(WeaponShellOptionType.IncreasedSlAll);

        var effects = Slots
            .Select(slot => Piece(worn, slot))
            .OfType<IItemInstance>()
            .SelectMany(piece => cardCatalog.GetItemBCards(piece.ItemVNum))
            .Concat(titleBCards)
            .Concat(Slots.Select(slot => Worn(worn, slot)).OfType<WearableInstance>().SelectMany(runeEffects.GetEffects))
            .Concat((character.BuffState()?.Values ?? []).SelectMany(buff => buff.BCards))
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
