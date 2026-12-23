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
        private const byte Unbound = 0;
        private const byte OwnFairy = 1;
        private const byte SomeoneElsesFairy = 2;

        // The client shows a fairy's level where other equipment has its rarity.
        public static short ShownRarity(this IItemInstance item) => item.IsFairy() ? item.Upgrade : item.Rare;

        public static byte ShownUpgrade(this IItemInstance item) => item.IsFairy() ? (byte)0 : item.Upgrade;

        public static byte ShownSecondUpgrade(this IItemInstance item, long characterId) => item switch
        {
            SpecialistInstance specialist => specialist.SpStoneUpgrade,
            _ when !item.IsFairy() || item.BoundCharacterId == null => Unbound,
            _ => item.IsBoundToAnother(characterId) ? SomeoneElsesFairy : OwnFairy,
        };

        public static IvnSubPacket GenerateIvnSubPacket(this IItemInstance? itemInstance, PocketType type,
            short slot, long characterId)
        {
            if (itemInstance == null)
            {
                return new IvnSubPacket
                {
                    Slot = slot
                };
            }

            return new IvnSubPacket
            {
                Slot = slot,
                VNum = itemInstance.ItemVNum,
                IsLimited = itemInstance.IsLimited,
                RareAmount = type is PocketType.Equipment or PocketType.Specialist or PocketType.Costume
                    ? itemInstance.ShownRarity()
                    : itemInstance.Amount,
                UpgradeDesign = type == PocketType.Costume ? itemInstance.CostumeHours() : itemInstance.ShownUpgrade(),
                SecondUpgrade = itemInstance.ShownSecondUpgrade(characterId),
                RuneLevel = itemInstance.ShownRuneLevel()
            };
        }

        // A time-limited costume shows its whole validity until it is first worn, and 0 from then on.
        public static short CostumeHours(this IItemInstance item) =>
            item.ItemDeleteTime == null && item.Item.ItemValidTime > 0 ? (short)(item.Item.ItemValidTime / 3600) : (short)0;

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
                    Rare = itemInstance.ShownRarity(), Upgrade = itemInstance.ShownUpgrade()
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
                    IvnSubPackets = new List<IvnSubPacket> { new() { Slot = slot } }
                };
            }

            return new IvnPacket
            {
                Type = type,
                IvnSubPackets = new List<IvnSubPacket>
                {
                    itemInstance.ItemInstance.GenerateIvnSubPacket(itemInstance.Type.ToPocketType(), slot, itemInstance.CharacterId)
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
                IvnSubPackets = itemInstance.Select(item => item.ItemInstance.GenerateIvnSubPacket(type, item.Slot, item.CharacterId))
                    .ToList()
            };

        }
    }
}
