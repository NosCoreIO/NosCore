//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.InventoryService
{
    // The order a sort leaves the items of the bag, or of a warehouse, in.
    public static class BagSortOrder
    {
        // Only these slots have been seen in a sorted equipment pocket; the others come after them.
        private static readonly EquipmentType[] EquipmentSlots =
        [
            EquipmentType.MainWeapon, EquipmentType.SecondaryWeapon, EquipmentType.Hat, EquipmentType.Armor,
            EquipmentType.Mask, EquipmentType.Gloves, EquipmentType.Boots, EquipmentType.Necklace,
            EquipmentType.Bracelet, EquipmentType.Fairy, EquipmentType.Amulet
        ];

        public static IEnumerable<InventoryItemInstance> Sort(NoscorePocketType pocket, IEnumerable<InventoryItemInstance> items) =>
            Sort(pocket, items, i => i.ItemInstance, i => i.Slot);

        // A warehouse holds the items of every pocket, which stay together in the order of the bag's tabs.
        public static IEnumerable<StoredItem> Sort(IEnumerable<StoredItem> items) =>
            items.GroupBy(i => i.Item.Item.Type)
                .OrderBy(pocket => pocket.Key)
                .SelectMany(pocket => Sort(pocket.Key, pocket, i => i.Item, i => i.Slot));

        private static IEnumerable<T> Sort<T>(NoscorePocketType pocket, IEnumerable<T> items, Func<T, IItemInstance> instance,
            Func<T, short> slot) =>
            (pocket == NoscorePocketType.Equipment
                ? items.OrderBy(i => EquipmentRank(instance(i).Item))
                    .ThenBy(i => instance(i).Item.ItemType)
                    .ThenByDescending(i => instance(i).Item.LevelMinimum)
                : items.OrderBy(i => instance(i).Item.ItemType))
            .ThenByDescending(i => instance(i).ItemVNum)
            .ThenBy(slot);

        private static int EquipmentRank(Item item)
        {
            if (item.ItemType is not (ItemType.Weapon or ItemType.Armor or ItemType.Fashion or ItemType.Jewelery
                or ItemType.Specialist))
            {
                return int.MaxValue;
            }

            var rank = Array.IndexOf(EquipmentSlots, item.EquipmentSlot);
            return rank >= 0 ? rank : EquipmentSlots.Length + (int)item.EquipmentSlot;
        }
    }
}
