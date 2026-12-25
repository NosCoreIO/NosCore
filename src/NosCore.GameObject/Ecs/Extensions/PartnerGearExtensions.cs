//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PartnerGearExtensions
{
    /// <summary>
    /// What a partner's worn gear adds, and its specialist card while it is transformed. A partner fights with its
    /// one weapon whatever its attack class, so the weapon feeds both the melee and the ranged profile.
    /// </summary>
    public static EquipmentStats GearStats(this Mate partner, Inventory ownerInventory)
    {
        if (partner.EquipmentPocket is not { } pocket)
        {
            return EquipmentStats.None;
        }

        var stats = EquipmentStats.None;
        if (Worn(ownerInventory, pocket, EquipmentType.MainWeapon) is { } weapon)
        {
            var minHit = Sum(weapon.DamageMinimum, weapon.Item?.DamageMinimum);
            var maxHit = Sum(weapon.DamageMaximum, weapon.Item?.DamageMaximum);
            var hitRate = Sum(weapon.HitRate, weapon.Item?.HitRate);
            var criticalChance = Sum(weapon.CriticalLuckRate, weapon.Item?.CriticalLuckRate);
            var criticalRate = Sum(weapon.CriticalRate, weapon.Item?.CriticalRate);
            stats = stats with
            {
                MinHit = minHit,
                MaxHit = maxHit,
                HitRate = hitRate,
                CriticalChance = criticalChance,
                CriticalRate = criticalRate,
                MainWeaponUpgrade = weapon.Upgrade,
                MinDistance = minHit,
                MaxDistance = maxHit,
                DistanceRate = hitRate,
                DistanceCriticalChance = criticalChance,
                DistanceCriticalRate = criticalRate,
                SecondaryWeaponUpgrade = weapon.Upgrade,
            };
        }

        if (Worn(ownerInventory, pocket, EquipmentType.Armor) is { } armour)
        {
            stats = stats with
            {
                ArmourUpgrade = armour.Upgrade,
                ArmourCloseDefence = Sum(armour.CloseDefence, armour.Item?.CloseDefence),
                ArmourDistanceDefence = Sum(armour.DistanceDefence, armour.Item?.DistanceDefence),
                ArmourMagicDefence = Sum(armour.MagicDefence, armour.Item?.MagicDefence),
            };
        }

        var card = partner.SpecialistMorph != null
            ? ownerInventory.LoadBySlotAndType(EquipmentType.Sp, pocket)?.ItemInstance as SpecialistInstance
            : null;
        foreach (var piece in new[] { EquipmentType.Armor, EquipmentType.Gloves, EquipmentType.Boots }
                     .Select(slot => Worn(ownerInventory, pocket, slot)).OfType<WearableInstance>())
        {
            stats = AddDefences(stats, piece, piece.Item);
        }

        if (card != null)
        {
            stats = AddDefences(stats, card, card.Item) with
            {
                MinHit = stats.MinHit + Sum(card.DamageMinimum, card.Item?.DamageMinimum),
                MaxHit = stats.MaxHit + Sum(card.DamageMaximum, card.Item?.DamageMaximum),
                MinDistance = stats.MinDistance + Sum(card.DamageMinimum, card.Item?.DamageMinimum),
                MaxDistance = stats.MaxDistance + Sum(card.DamageMaximum, card.Item?.DamageMaximum),
                ElementRate = stats.ElementRate + Sum(card.ElementRate, card.Item?.ElementRate),
                Element = card.Item?.Element ?? ElementType.Neutral,
            };
        }

        return stats;
    }

    private static EquipmentStats AddDefences(EquipmentStats stats, WearableInstanceDto piece, Item? item) => stats with
    {
        CloseDefence = stats.CloseDefence + Sum(piece.CloseDefence, item?.CloseDefence),
        DistanceDefence = stats.DistanceDefence + Sum(piece.DistanceDefence, item?.DistanceDefence),
        MagicDefence = stats.MagicDefence + Sum(piece.MagicDefence, item?.MagicDefence),
        DefenceDodge = stats.DefenceDodge + Sum(piece.DefenceDodge, item?.DefenceDodge),
        DistanceDefenceDodge = stats.DistanceDefenceDodge + Sum(piece.DistanceDefenceDodge, item?.DistanceDefenceDodge),
        FireResistance = stats.FireResistance + Sum(piece.FireResistance, item?.FireResistance),
        WaterResistance = stats.WaterResistance + Sum(piece.WaterResistance, item?.WaterResistance),
        LightResistance = stats.LightResistance + Sum(piece.LightResistance, item?.LightResistance),
        DarkResistance = stats.DarkResistance + Sum(piece.DarkResistance, item?.DarkResistance),
    };

    private static WearableInstance? Worn(Inventory inventory, NoscorePocketType pocket, EquipmentType slot) =>
        inventory.LoadBySlotAndType(slot, pocket)?.ItemInstance as WearableInstance;

    private static int Sum(short? instanceValue, short? itemValue) =>
        (instanceValue ?? 0) + (itemValue ?? 0);

    private static int Sum(byte? instanceValue, byte? itemValue) =>
        (instanceValue ?? 0) + (itemValue ?? 0);
}
