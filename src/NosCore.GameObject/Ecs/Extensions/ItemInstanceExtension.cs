//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Warehouse;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class IItemInstanceExtension
    {
        public static IvnSubPacket GenerateIvnSubPacket(this IItemInstance? itemInstance, PocketType type,
            short slot)
        {
            if (itemInstance == null)
            {
                return new IvnSubPacket
                {
                    Slot = slot
                }.ShapedFor(type);
            }

            return new IvnSubPacket
            {
                Slot = slot,
                VNum = itemInstance.ItemVNum,
                IsLimited = itemInstance.IsLimited,
                RareAmount = type is PocketType.Equipment or PocketType.Specialist or PocketType.Costume
                    ? itemInstance.Rare
                    : itemInstance.Amount,
                UpgradeDesign = type == PocketType.Costume ? itemInstance.CostumeHours() : itemInstance.Upgrade,
                SecondUpgrade = itemInstance is SpecialistInstance specialist ? specialist.SpStoneUpgrade : (byte)0
            }.ShapedFor(type);
        }

        // A time-limited costume shows its whole validity until it is first worn, and 0 from then on.
        public static short CostumeHours(this IItemInstance item) =>
            item.ItemDeleteTime == null && item.Item.ItemValidTime > 0 ? (short)(item.Item.ItemValidTime / 3600) : (short)0;

        // The client reads a different number of item fields per pocket: equipment all seven, specialist cards
        // and costumes five, the other pockets four in a one-slot ivn and three in a whole-pocket inv.
        public static IvnSubPacket ShapedFor(this IvnSubPacket packet, PocketType type)
        {
            if (type == PocketType.Equipment)
            {
                return packet;
            }

            packet.Unknown5 = null;
            packet.Unknown6 = null;
            if (type is PocketType.Specialist or PocketType.Costume)
            {
                return packet;
            }

            packet.SecondUpgrade = null;
            return packet;
        }

        public static IvnSubPacket ShapedForInv(this IvnSubPacket packet, PocketType type)
        {
            packet.ShapedFor(type);
            if (type is not (PocketType.Equipment or PocketType.Specialist or PocketType.Costume))
            {
                packet.UpgradeDesign = null;
            }

            return packet;
        }

        public static WarehouseSubPacket GenerateWarehouseSubPacket(this IItemInstance? itemInstance, short slot)
        {
            if (itemInstance == null)
            {
                return new WarehouseSubPacket { Slot = slot };
            }

            var type = itemInstance is SpecialistInstance ? PocketType.Specialist : itemInstance.Item.Type.ToPocketType();
            return type switch
            {
                PocketType.Equipment => new WarehouseSubPacket
                {
                    Slot = slot, VNum = itemInstance.ItemVNum, IsLimited = itemInstance.IsLimited, Type = type, Amount = itemInstance.Amount,
                    Rare = itemInstance.Rare, Upgrade = itemInstance.Upgrade
                },
                PocketType.Specialist => new WarehouseSubPacket
                {
                    Slot = slot, VNum = itemInstance.ItemVNum, IsLimited = itemInstance.IsLimited, Type = type, Amount = itemInstance.Upgrade,
                    Rare = itemInstance is SpecialistInstance specialist ? specialist.SpStoneUpgrade : (short)0
                },
                _ => new WarehouseSubPacket
                {
                    Slot = slot, VNum = itemInstance.ItemVNum, IsLimited = itemInstance.IsLimited, Type = type, Amount = itemInstance.Amount
                }
            };
        }

        public static IvnPacket GeneratePocketChange(this InventoryItemInstance? itemInstance,
            PocketType type,
            short slot)
        {
            if (itemInstance == null)
            {
                return new IvnPacket
                {
                    Type = type,
                    IvnSubPackets = new List<IvnSubPacket> { ((IItemInstance?)null).GenerateIvnSubPacket(type, slot) }
                };
            }

            return new IvnPacket
            {
                Type = type,
                IvnSubPackets = new List<IvnSubPacket>
                {
                    itemInstance.ItemInstance.GenerateIvnSubPacket(itemInstance.Type.ToPocketType(), slot)
                }
            };
        }

        public static IvnPacket? GeneratePocketChange(this List<InventoryItemInstance> itemInstance)
        {
            if (itemInstance.Count <= 0)
            {
                return null;
            }

            var type = itemInstance[0].Type.ToPocketType();
            return new IvnPacket
            {
                Type = type,
                IvnSubPackets = itemInstance.Select(item => item.ItemInstance.GenerateIvnSubPacket(type, item.Slot))
                    .ToList()
            };

        }
    }
}
