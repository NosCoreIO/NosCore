//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService
{
    public static class InventoryServiceExtensions
    {
        public static InventoryItemInstance? DeleteFromTypeAndSlot(this IInventoryService inventoryService, InventoryHolder holder,
            NoscorePocketType type, EquipmentType slot) => inventoryService.DeleteFromTypeAndSlot(holder, type, (short)slot);

        // Places the item and says how much of it went in, read from what the pocket did rather than
        // assumed: Left is what stays in the item, to be put somewhere else.
        public static (short Placed, short Left, List<InventoryItemInstance> Changed) AddAsMuchAsFits(
            this IInventoryService inventoryService, InventoryHolder holder, IItemInstance item, long characterId)
        {
            var wanted = item.Amount;
            var entry = InventoryItemInstance.Create(item, characterId);
            var changed = inventoryService.AddItemToPocket(holder, entry) ?? [];
            var left = changed.Any(c => c.ItemInstanceId == entry.ItemInstanceId) ? (short)0 : item.Amount;
            return ((short)(wanted - left), left, changed);
        }

        // Takes the amount from as many stacks as it needs, never from what is worn, and returns
        // the refresh for every stack it touched.
        public static List<IvnPacket> RemoveItemAmountByVNum(this IInventoryService inventoryService, InventoryHolder holder,
            int vNum, int amount) =>
            inventoryService.RemoveItemAmount(holder, item => item.ItemVNum == vNum, amount);

        public static List<IvnPacket> RemoveItemAmount(this IInventoryService inventoryService, InventoryHolder holder,
            Func<IItemInstance, bool> matches, int amount)
        {
            var packets = new List<IvnPacket>();
            var stacks = holder.Inventory.Values
                .Where(s => !s.Type.IsWorn() && s.ItemInstance is { } item && matches(item))
                .OrderBy(s => s.Type).ThenBy(s => s.Slot)
                .ToList();
            foreach (var stack in stacks)
            {
                if (amount <= 0)
                {
                    break;
                }

                var taken = (short)Math.Min(amount, stack.ItemInstance.Amount);
                var left = inventoryService.RemoveItemAmountFromInventory(holder, taken, stack.ItemInstanceId);
                amount -= taken;
                packets.Add(left.GeneratePocketChange(stack.Type.ToPocketType(), stack.Slot));
            }

            return packets;
        }
    }
}
