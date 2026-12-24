//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Warehouse;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MinilandService;

namespace NosCore.GameObject.Services.WarehouseService
{
    // The miniland warehouse, which the account shares, and the character's own partner backpack.
    public class PersonalWarehouseService(IWarehouseTransferService transfer, IWarehouseService warehouseService,
        IMinilandService minilandService) : IPersonalWarehouseService
    {
        private const int PartnerBackpackSize = 50;

        public async Task SendCarriedStoragesAsync(ClientSession session)
        {
            var bonuses = session.Character.StaticBonusList;
            if (bonuses.Any(s => s.StaticBonusType == StaticBonusType.PetBasket))
            {
                await session.SendPacketAsync(new IbPacket { Storage = CarriedStorageType.PetBasket, IsAvailable = true });
            }

            if (bonuses.Any(s => s.StaticBonusType == StaticBonusType.PetBackPack))
            {
                await session.SendPacketAsync(new IbPacket { Storage = CarriedStorageType.PartnerBackpack, IsAvailable = true });
            }
        }

        public async Task OpenAsync(ClientSession session, WarehouseType warehouseType)
        {
            if (session.Character.CastLine != null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotWarehouseWhileFishing));
                return;
            }

            var slots = Slots(session, warehouseType);
            if (warehouseType == WarehouseType.Warehouse)
            {
                _ = await warehouseService.ShareAsync(slots.OwnerId, slots.Size);
            }

            var items = await transfer.OpenItemsAsync(session, slots.OwnerId, slots.Type);
            session.Character.OpenWarehouse(warehouseType);
            await SendAllAsync(session, slots, items);
        }

        private static Task SendAllAsync(ClientSession session, WarehouseSlots slots, List<StoredItem> stored)
        {
            var items = stored.Select(s => s.Item.GenerateWarehouseSubPacket(s.Slot)).ToList();
            IPacket packet = slots.Type == WarehouseType.PetWarehouse
                ? new PStashAllPacket { WarehouseSize = (byte)slots.Size, Items = items }
                : new StashAllPacket { WarehouseSize = (byte)slots.Size, Items = items };
            return session.SendPacketAsync(packet);
        }

        public Task<IItemInstance?> GetItemAsync(ClientSession session, WarehouseType warehouseType, short warehouseSlot) =>
            transfer.GetItemAsync(session.Character.CharacterId, warehouseType, warehouseSlot);

        public Task DepositAsync(ClientSession session, WarehouseType warehouseType, PocketType pocket, short slot,
            short amount, short warehouseSlot)
        {
            if (!CanUse(session, warehouseType) || pocket is PocketType.Miniland)
            {
                return Task.CompletedTask;
            }

            if (warehouseType == WarehouseType.Warehouse
                && session.Character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket)?.ItemInstance?.Item.ItemType
                    is ItemType.Quest1 or ItemType.Quest2)
            {
                return session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotStoreInWarehouse));
            }

            return transfer.DepositAsync(session, Slots(session, warehouseType), pocket, slot, amount, warehouseSlot);
        }

        public Task WithdrawAsync(ClientSession session, WarehouseType warehouseType, short warehouseSlot, short amount) =>
            !CanUse(session, warehouseType)
                ? Task.CompletedTask
                : transfer.WithdrawAsync(session, Slots(session, warehouseType), warehouseSlot, amount);

        public Task MoveAsync(ClientSession session, WarehouseType warehouseType, short sourceSlot, short amount,
            short destinationSlot) =>
            !CanUse(session, warehouseType)
                ? Task.CompletedTask
                : transfer.MoveAsync(session, Slots(session, warehouseType), sourceSlot, amount, destinationSlot);

        public async Task SortAsync(ClientSession session, WarehouseType warehouseType)
        {
            if (!CanUse(session, warehouseType))
            {
                return;
            }

            var slots = Slots(session, warehouseType);
            await transfer.SortAsync(slots);
            await SendAllAsync(session, slots, await transfer.GetItemsAsync(slots.OwnerId, slots.Type));
        }

        private static bool CanUse(ClientSession session, WarehouseType warehouseType) =>
            session.Character.IsWarehouseOpen(warehouseType) && !session.Character.InExchangeOrShop;

        private WarehouseSlots Slots(ClientSession session, WarehouseType warehouseType)
        {
            var character = session.Character;
            var size = warehouseType == WarehouseType.PetWarehouse
                ? character.StaticBonusList.Any(s => s.StaticBonusType == StaticBonusType.PetBackPack) ? PartnerBackpackSize : 0
                : character.Inventory.Values
                    .Where(s => s.ItemInstance.Item.IsWarehouse && minilandService.IsInstalled(character.CharacterId, s))
                    .Select(s => (int)s.ItemInstance.Item.MinilandObjectPoint)
                    .DefaultIfEmpty(0)
                    .Max();
            return new WarehouseSlots(character.CharacterId, warehouseType, size);
        }
    }
}
