//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService
{
    // Reads and removals that need nothing but the items; placing items goes through IInventoryService.
    public static class InventoryExtensions
    {
        public static IEnumerable<InventoryItemInstance> GetAll(this Inventory inventory) => inventory.Items.Select(s => s.Value);

        // Null when the slot is empty or, against the inventory's own rules, holds several items. The slot is an
        // int so that a literal slot number does not also match the EquipmentType overload.
        public static InventoryItemInstance? LoadBySlotAndType(this Inventory inventory, int slot, NoscorePocketType type)
        {
            // Gear stats read every worn slot on each hit, so this walks the pocket without LINQ.
            lock (inventory.Gate)
            {
                InventoryItemInstance? retItem = null;
                foreach (var (_, item) in inventory.Items)
                {
                    if (item.Slot != slot || item.Type != type)
                    {
                        continue;
                    }

                    if (retItem != null)
                    {
                        return null;
                    }

                    retItem = item;
                }

                return retItem;
            }
        }

        public static InventoryItemInstance? LoadBySlotAndType(this Inventory inventory, EquipmentType slot,
            NoscorePocketType type) => inventory.LoadBySlotAndType((short)slot, type);

        // Every worn piece in one pass, indexed by equipment slot; a slot holding several items reads as empty,
        // as it does through LoadBySlotAndType.
        public static InventoryItemInstance?[] LoadWornBySlot(this Inventory inventory)
        {
            var worn = new InventoryItemInstance?[InventoryService.WornSlots];
            List<short>? shared = null;
            lock (inventory.Gate)
            {
                foreach (var (_, item) in inventory.Items)
                {
                    if (item.Type != NoscorePocketType.Wear || item.Slot < 0 || item.Slot >= worn.Length)
                    {
                        continue;
                    }

                    if (worn[item.Slot] != null)
                    {
                        (shared ??= []).Add(item.Slot);
                    }

                    worn[item.Slot] = item;
                }
            }

            foreach (var slot in shared ?? [])
            {
                worn[slot] = null;
            }

            return worn;
        }

        // The slots of a pocket that hold more than one item, which the inventory's rules never allow.
        public static IEnumerable<(NoscorePocketType Pocket, short Slot)> SharedSlots(this Inventory inventory)
        {
            lock (inventory.Gate)
            {
                return inventory.Items.Values.GroupBy(i => (i.Type, i.Slot)).Where(g => g.Count() > 1)
                    .Select(g => g.Key).ToList();
            }
        }

        public static int CountItem(this Inventory inventory, int itemVNum) =>
            inventory.CountItem(item => item.ItemVNum == itemVNum);

        public static int CountItem(this Inventory inventory, Func<IItemInstance, bool> matches)
        {
            lock (inventory.Gate)
            {
                return inventory.Items.Select(s => s.Value).Where(s => !s.Type.IsWorn() && s.ItemInstance is { } item && matches(item))
                    .Sum(i => i.ItemInstance?.Amount ?? 0);
            }
        }

        public static int CountItemInAnPocket(this Inventory inventory, NoscorePocketType inv)
        {
            lock (inventory.Gate)
            {
                return inventory.Items.Count(s => s.Value.Type == inv);
            }
        }

        // Copies of every entry and its item as they stand at one moment.
        public static IReadOnlyList<InventoryItemInstance> Snapshot(this Inventory inventory) => inventory.Snapshot(out _);

        internal static IReadOnlyList<InventoryItemInstance> Snapshot(this Inventory inventory, out ItemPayment? payment)
        {
            lock (inventory.Gate)
            {
                payment = inventory.LastPayment;
                return inventory.Items.Values.Select(i => new InventoryItemInstance((IItemInstance)i.ItemInstance.Clone())
                {
                    Id = i.Id,
                    CharacterId = i.CharacterId,
                    Slot = i.Slot,
                    Type = i.Type,
                }).ToList();
            }
        }

        // Returns what is left in the slot: null once the item is gone.
        public static InventoryItemInstance? DeleteById(this Inventory inventory, Guid id)
        {
            lock (inventory.Gate)
            {
                return inventory.Items.TryGetValue(id, out var inv) ? inventory.Delete(inv) : null;
            }
        }

        internal static InventoryItemInstance? Delete(this Inventory inventory, InventoryItemInstance inv) =>
            inventory.Items.TryRemove(inv.ItemInstanceId, out var value) ? null : value;

        // A prize can save this bag before the purchase finishes or the refund is requested.
        internal static bool TryPay(this Inventory inventory, InventoryItemInstance source, short amount, out ItemPayment? payment)
        {
            lock (inventory.Gate)
            {
                payment = inventory.TryConsume(source, amount) ? inventory.RecordPayment() : null;
                return payment != null;
            }
        }

        public static bool TryConsume(this Inventory inventory, InventoryItemInstance source, short amount)
        {
            lock (inventory.Gate)
            {
                if (amount <= 0
                    || !inventory.Items.TryGetValue(source.ItemInstanceId, out var inv)
                    || inv.ItemInstance == null
                    || inv.ItemInstance.Amount < amount)
                {
                    return false;
                }

                inv.ItemInstance.Amount -= amount;
                if (inv.ItemInstance.Amount == 0)
                {
                    inventory.Items.TryRemove(inv.ItemInstanceId, out _);
                }

                return true;
            }
        }

        // Takes back exactly what a placement added, or nothing once any of its stacks has been used.
        public static bool TryUndoPlacement(this Inventory inventory, IReadOnlyCollection<PlacedStack> placed)
        {
            lock (inventory.Gate)
            {
                // A stack below what the placement left in it has been used since, so the placement stands.
                if (placed.Any(p => !inventory.Items.TryGetValue(p.Stack.ItemInstanceId, out var held) || held.ItemInstance.Amount < p.Amount))
                {
                    return false;
                }

                foreach (var p in placed)
                {
                    inventory.TryConsume(p.Stack, p.Added);
                }

                return true;
            }
        }
    }
}
