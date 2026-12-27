//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Warehouse;
using System;
using System.Collections.Generic;
using NosCore.GameObject.Services.ShellOptionService;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.WarehouseService
{
    public class WarehouseTransferService(IBagTransferService bag, IWarehouseHub warehouseHub,
        IWarehouseService warehouseService, IDao<IItemInstanceDto?, Guid> itemInstanceDao, IItemGenerationService itemProvider,
        IShellOptionService shellOptionService, IClock clock,
        IOptions<WorldConfiguration> worldConfiguration, IPlayerActionLogService playerActionLog)
        : IWarehouseTransferService
    {
        private const byte ItemArgument = 2;

        public async Task<List<StoredItem>> OpenItemsAsync(ClientSession session, long ownerId, WarehouseType warehouseType)
        {
            var items = await GetItemsAsync(ownerId, warehouseType);
            var kept = new List<StoredItem>();
            foreach (var stored in items)
            {
                if (!IsExpired(stored.Item) || !await DiscardExpiredAsync(session, stored))
                {
                    kept.Add(stored);
                }
            }

            return kept;
        }

        private bool IsExpired(IItemInstance item) =>
            item.ItemDeleteTime is { } deleteTime && deleteTime <= clock.GetCurrentInstant();

        private async Task<bool> DiscardExpiredAsync(ClientSession session, StoredItem stored)
        {
            if (!await warehouseHub.DeleteWarehouseItemAsync(stored.Item.Id))
            {
                return false;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow,
                Game18NConstString.ItemDisappeared, ItemArgument, stored.Item.ItemVNum.ToString()));
            return true;
        }

        public Task<List<StoredItem>> GetItemsAsync(long ownerId, WarehouseType warehouseType) =>
            MapExecutor.StepAwayAsync(() => ReadItemsAsync(ownerId, warehouseType));

        private async Task<List<StoredItem>> ReadItemsAsync(long ownerId, WarehouseType warehouseType)
        {
            var links = await warehouseHub.GetWarehouseItems(null, ownerId, warehouseType, null);
            var ids = links.Select(s => s.ItemInstance.Id).ToList();
            var instances = (await itemInstanceDao.Where(s => ids.Contains(s.Id)).ToListAsync())
                .OfType<IItemInstanceDto>().ToDictionary(s => s.Id);
            var items = links.Where(s => instances.ContainsKey(s.ItemInstance.Id))
                .Select(s => new StoredItem(s.Slot, itemProvider.Convert(instances[s.ItemInstance.Id]))).ToList();

            await shellOptionService.AttachAsync(items.Select(s => s.Item));
            return items;
        }

        public Task<IItemInstance?> GetItemAsync(long ownerId, WarehouseType warehouseType, short warehouseSlot) =>
            MapExecutor.StepAwayAsync(() => ReadItemAsync(ownerId, warehouseType, warehouseSlot));

        private async Task<IItemInstance?> ReadItemAsync(long ownerId, WarehouseType warehouseType, short warehouseSlot)
        {
            if (warehouseSlot is < byte.MinValue or > byte.MaxValue)
            {
                return null;
            }

            var link = (await warehouseHub.GetWarehouseItems(null, ownerId, warehouseType, (byte)warehouseSlot)).FirstOrDefault();
            var instance = link == null ? null : await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == link.ItemInstance.Id);
            if (instance == null)
            {
                return null;
            }

            var item = itemProvider.Convert(instance);
            await shellOptionService.AttachAsync([item]);
            return item;
        }

        public async Task<Deposit?> DepositAsync(ClientSession session, WarehouseSlots warehouse, PocketType pocket,
            short slot, short amount, short warehouseSlot)
        {
            var inventory = session.Character.Inventory;
            var source = inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket);
            if (source?.ItemInstance == null
                || amount <= 0 || amount > source.ItemInstance.Amount
                || warehouseSlot < 0 || warehouseSlot >= warehouse.Size)
            {
                return null;
            }

            var occupant = (await GetItemsAsync(warehouse.OwnerId, warehouse.Type)).FirstOrDefault(s => s.Slot == warehouseSlot);
            if (occupant.Item != null)
            {
                var stacked = CanStack(source.ItemInstance, occupant.Item)
                    ? await StackAsync(session, warehouse, source, pocket, slot, amount, occupant)
                    : null;
                if (stacked == null)
                {
                    await ShowSlotsAsync(session, warehouse, warehouseSlot);
                }

                return stacked;
            }

            var stored = (IItemInstance)source.ItemInstance.Clone();
            stored.Id = Guid.NewGuid();
            stored.Amount = amount;
            if (!await bag.TakeOutAsync(session, source, amount, async () =>
                    await itemInstanceDao.TryInsertOrUpdateAsync(stored) != null
                    && await CopyOptionsAsync(source.ItemInstanceId, stored)
                    && await warehouseService.DepositItemAsync(warehouse.OwnerId, warehouse.Type,
                        GameObjectMapper.ToItemInstanceDto(stored), warehouseSlot)))
            {
                await ShowSlotsAsync(session, warehouse, warehouseSlot);
                return null;
            }

            RecordDeposit(session, warehouse, source, amount);
            await SendSlotAsync(session, warehouse.Type, stored, warehouseSlot);
            await session.SendPacketAsync(inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket)
                .GeneratePocketChange(pocket, slot));
            return new Deposit(stored, amount);
        }

        // The bag stack is named rather than the warehouse copy, so the row joins that stack's other actions.
        private void RecordDeposit(ClientSession session, WarehouseSlots warehouse, InventoryItemInstance source, short amount) =>
            playerActionLog.Record(session.Character,
                PlayerAction.OfItem(PlayerActionType.WarehouseDeposited, source.ItemInstance, amount) with { Warehouse = warehouse.Type });

        private static bool CanStack(IItemInstance item, IItemInstance stack) =>
            item.ItemVNum == stack.ItemVNum && item.IsLimited == stack.IsLimited
            && item.Item.Type is NoscorePocketType.Main or NoscorePocketType.Etc;

        private async Task<Deposit?> StackAsync(ClientSession session, WarehouseSlots warehouse,
            InventoryItemInstance source, PocketType pocket, short slot, short amount, StoredItem stack)
        {
            var maxAmount = worldConfiguration.Value.MaxItemAmount;
            var moved = (short)Math.Min(amount, maxAmount - stack.Item.Amount);
            if (moved <= 0 || !await bag.TakeOutAsync(session, source, moved, () => warehouseService.StackItemAsync(
                    warehouse.OwnerId, warehouse.Type, stack.Slot, stack.Item.ItemVNum, moved, maxAmount)))
            {
                return null;
            }

            RecordDeposit(session, warehouse, source, moved);
            stack.Item.Amount += moved;
            await SendSlotAsync(session, warehouse.Type, stack.Item, stack.Slot);
            await session.SendPacketAsync(session.Character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket)
                .GeneratePocketChange(pocket, slot));
            return new Deposit(stack.Item, moved);
        }

        public async Task<IItemInstance?> WithdrawAsync(ClientSession session, WarehouseSlots warehouse, short warehouseSlot,
            short amount)
        {
            var stored = (await GetItemsAsync(warehouse.OwnerId, warehouse.Type)).FirstOrDefault(s => s.Slot == warehouseSlot);
            if (stored.Item == null || amount <= 0 || amount > stored.Item.Amount)
            {
                await ShowSlotsAsync(session, warehouse, warehouseSlot);
                return null;
            }

            if (IsExpired(stored.Item))
            {
                if (await DiscardExpiredAsync(session, stored))
                {
                    await SendSlotAsync(session, warehouse.Type, null, warehouseSlot);
                }

                return null;
            }

            var whole = amount == stored.Item.Amount;
            var taken = (IItemInstance)stored.Item.Clone();
            taken.Id = Guid.NewGuid();
            taken.Amount = amount;
            var (state, placed) = await bag.PutInAsync(session, () => TakeAsync(stored.Item.Id, taken));
            if (state == BagTransferState.NoRoom)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
                return null;
            }

            if (state != BagTransferState.Stored)
            {
                await ShowSlotsAsync(session, warehouse, warehouseSlot);
                return null;
            }

            var added = placed.Select(p => p.Stack).ToList();

            IItemInstance? left = null;
            if (!whole)
            {
                stored.Item.Amount -= amount;
                left = stored.Item;
            }

            foreach (var action in PlayerAction.OfPlaced(PlayerActionType.WarehouseWithdrawn, placed))
            {
                playerActionLog.Record(session.Character, action with { Warehouse = warehouse.Type });
            }

            await session.SendPacketAsync(added.GeneratePocketChange());
            await SendSlotAsync(session, warehouse.Type, left, warehouseSlot);
            return taken;
        }

        // Taking the last of the original deletes its options, so the copy gets its own first.
        private async Task<BagArrival?> TakeAsync(Guid storedId, IItemInstance taken) =>
            (taken is not IItemWithOptions || (await itemInstanceDao.TryInsertOrUpdateAsync(taken) != null
                && await CopyOptionsAsync(storedId, taken)))
            && await warehouseService.TakeItemAsync(storedId, taken.Amount)
                ? new BagArrival(taken)
                : null;

        public async Task MoveAsync(ClientSession session, WarehouseSlots warehouse, short sourceSlot, short amount,
            short destinationSlot)
        {
            if (sourceSlot == destinationSlot || amount <= 0 || destinationSlot < 0 || destinationSlot >= warehouse.Size)
            {
                return;
            }

            if (!await TryMoveAsync(session, warehouse, sourceSlot, amount, destinationSlot))
            {
                await ShowSlotsAsync(session, warehouse, sourceSlot, destinationSlot);
            }
        }

        private async Task<bool> TryMoveAsync(ClientSession session, WarehouseSlots warehouse, short sourceSlot, short amount,
            short destinationSlot)
        {
            var items = await GetItemsAsync(warehouse.OwnerId, warehouse.Type);
            var source = items.FirstOrDefault(s => s.Slot == sourceSlot);
            var destination = items.FirstOrDefault(s => s.Slot == destinationSlot);
            if (source.Item == null || amount > source.Item.Amount)
            {
                return false;
            }

            if (destination.Item != null && CanStack(source.Item, destination.Item))
            {
                var merged = await warehouseHub.MergeWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, sourceSlot,
                    destinationSlot, amount, worldConfiguration.Value.MaxItemAmount);
                if (merged <= 0)
                {
                    return false;
                }

                destination.Item.Amount += merged;
                source.Item.Amount -= merged;
                await SendSlotAsync(session, warehouse.Type, destination.Item, destinationSlot);
                await SendSlotAsync(session, warehouse.Type, source.Item.Amount > 0 ? source.Item : null, sourceSlot);
                return true;
            }

            if (destination.Item == null && amount < source.Item.Amount)
            {
                var split = (IItemInstance)source.Item.Clone();
                split.Id = Guid.NewGuid();
                split.Amount = amount;
                if (await MapExecutor.StepAwayAsync(() => itemInstanceDao.TryInsertOrUpdateAsync(split)) == null)
                {
                    return false;
                }

                if (!await warehouseHub.SplitWarehouseItemAsync(warehouse.OwnerId, warehouse.Type,
                        sourceSlot, destinationSlot, GameObjectMapper.ToItemInstanceDto(split)))
                {
                    _ = await MapExecutor.StepAwayAsync(() => itemInstanceDao.TryDeleteAsync(split.Id));
                    return false;
                }

                source.Item.Amount -= amount;
                await SendSlotAsync(session, warehouse.Type, split, destinationSlot);
                await SendSlotAsync(session, warehouse.Type, source.Item, sourceSlot);
                return true;
            }

            if (!await warehouseHub.MoveWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, sourceSlot, destinationSlot))
            {
                return false;
            }

            await SendSlotAsync(session, warehouse.Type, source.Item, destinationSlot);
            await SendSlotAsync(session, warehouse.Type, destination.Item, sourceSlot);
            return true;
        }

        public async Task SortAsync(WarehouseSlots warehouse)
        {
            var items = await GetItemsAsync(warehouse.OwnerId, warehouse.Type);
            _ = await warehouseHub.SortWarehouseItemsAsync(warehouse.OwnerId, warehouse.Type,
                BagSortOrder.Sort(items).Select(s => s.Item.Id).ToList());
        }

        // Another member may have changed these slots since the window was opened.
        private async Task ShowSlotsAsync(ClientSession session, WarehouseSlots warehouse, params short[] slots)
        {
            var items = await GetItemsAsync(warehouse.OwnerId, warehouse.Type);
            foreach (var slot in slots.Where(s => s >= 0 && s < warehouse.Size))
            {
                await SendSlotAsync(session, warehouse.Type, items.FirstOrDefault(s => s.Slot == slot).Item, slot);
            }
        }

        public Task SendSlotAsync(ClientSession session, WarehouseType warehouseType, IItemInstance? item, short slot)
        {
            List<WarehouseSubPacket> items = [item.GenerateWarehouseSubPacket(slot)];
            IPacket packet = warehouseType switch
            {
                WarehouseType.FamilyWareHouse => new FStashClientPacket { Items = items },
                WarehouseType.PetWarehouse => new PStashClientPacket { Items = items },
                _ => new StashClientPacket { Items = items }
            };
            return session.SendPacketAsync(packet);
        }

        // Options are stored against one instance id, so a copy under a new id needs rows of its own.
        private async Task<bool> CopyOptionsAsync(Guid fromItemInstanceId, IItemInstance copy) =>
            copy is not IItemWithOptions wearable || await shellOptionService.CopyAsync(fromItemInstanceId, wearable);
    }
}
