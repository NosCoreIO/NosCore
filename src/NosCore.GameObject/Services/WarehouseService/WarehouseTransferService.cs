//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NodaTime;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Warehouse;
using System;
using System.Collections.Generic;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Services.WarehouseService
{
    public class WarehouseTransferService(IInventoryService inventoryService, IWarehouseHub warehouseHub, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDao<InventoryItemInstanceDto, Guid> inventoryItemInstanceDao, IItemGenerationService itemProvider,
        ISaveService saveService, IItemDeliveryService itemDelivery, IShellOptionService shellOptionService,
        ILogger<WarehouseTransferService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock,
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
            if (!await warehouseHub.TakeWarehouseItemAsync(stored.LinkId, stored.Item.Amount))
            {
                return false;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow,
                Game18NConstString.ItemDisappeared, ItemArgument, stored.Item.ItemVNum.ToString()));
            return true;
        }

        public async Task<List<StoredItem>> GetItemsAsync(long ownerId, WarehouseType warehouseType)
        {
            var items = new List<StoredItem>();
            foreach (var link in await warehouseHub.GetWarehouseItems(null, ownerId, warehouseType, null))
            {
                var instance = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == link.ItemInstance.Id);
                if (instance != null)
                {
                    items.Add(new StoredItem(link.WarehouseItemId, link.Slot, itemProvider.Convert(instance)));
                }
            }

            await shellOptionService.AttachAsync(items.Select(s => s.Item));
            return items;
        }

        public async Task<IItemInstance?> GetItemAsync(long ownerId, WarehouseType warehouseType, short warehouseSlot)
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
                return CanStack(source.ItemInstance, occupant.Item)
                    ? await StackAsync(session, warehouse, source, pocket, slot, amount, occupant)
                    : null;
            }

            var stored = (IItemInstance)source.ItemInstance.Clone();
            stored.Id = Guid.NewGuid();
            stored.Amount = amount;
            // Taken from the bag before the warehouse holds it, so nothing written meanwhile can take it twice.
            if (!inventory.TryConsume(source, amount))
            {
                return null;
            }

            bool copied;
            try
            {
                copied = await itemInstanceDao.TryInsertOrUpdateAsync(stored) != null
                    && await CopyOptionsAsync(source.ItemInstanceId, stored);
            }
            catch
            {
                _ = await itemInstanceDao.TryDeleteAsync(stored.Id);
                await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
                throw;
            }

            if (!copied)
            {
                _ = await itemInstanceDao.TryDeleteAsync(stored.Id);
                await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
                return null;
            }

            bool deposited;
            try
            {
                deposited = await warehouseHub.AddWarehouseItemAsync(new WareHouseDepositRequest
                {
                    OwnerId = warehouse.OwnerId,
                    WarehouseType = warehouse.Type,
                    ItemInstance = GameObjectMapper.ToItemInstanceDto(stored),
                    Slot = warehouseSlot
                });
            }
            catch (Exception e)
            {
                // The warehouse may have stored it before failing, so only what it reads back decides.
                switch (await IsStoredAsync(warehouse, stored.Id))
                {
                    case true:
                        deposited = true;
                        break;
                    case false:
                        _ = await itemInstanceDao.TryDeleteAsync(stored.Id);
                        await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
                        throw;
                    default:
                        // Giving it back could leave it in both places; the copy is kept and named instead.
                        logger.LogError(e, logLanguage[LogLanguageKey.DEPOSIT_OUTCOME_UNKNOWN], stored.ItemVNum, amount,
                            session.Character.CharacterId, warehouseSlot, stored.Id);
                        if (!await saveService.SaveAsync(session))
                        {
                            logger.LogError(logLanguage[LogLanguageKey.DEPOSIT_DEBIT_NOT_SAVED], session.Character.CharacterId,
                                stored.ItemVNum, amount, warehouseSlot, stored.Id);
                        }

                        throw;
                }
            }

            if (!deposited)
            {
                // Nothing points at the copy, so one left behind is unreachable.
                _ = await itemInstanceDao.TryDeleteAsync(stored.Id);
                await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
                return null;
            }

            if (!inventory.ContainsKey(source.ItemInstanceId))
            {
                // The save below drops a bag row the inventory no longer holds, should this miss it.
                _ = await inventoryItemInstanceDao.TryDeleteAsync(source.Id);
            }

            // The warehouse side is already stored; the bag must not wait for the next save.
            if (!await saveService.SaveAsync(session) && await UndoDepositAsync(session, warehouse, source, amount, stored.Id))
            {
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
            var inventory = session.Character.Inventory;
            if (moved <= 0 || !inventory.TryConsume(source, moved))
            {
                return null;
            }

            short stacked;
            try
            {
                stacked = await warehouseHub.StackWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, stack.Slot,
                    stack.Item.ItemVNum, moved, maxAmount);
            }
            catch (Exception e)
            {
                // The warehouse may have added to the stack before failing, so only what it reads back decides.
                var now = await StoredAmountAsync(warehouse, stack.LinkId);
                if (now == null)
                {
                    logger.LogError(e, logLanguage[LogLanguageKey.DEPOSIT_OUTCOME_UNKNOWN], stack.Item.ItemVNum, moved,
                        session.Character.CharacterId, stack.Slot, stack.Item.Id);
                    await saveService.SaveAsync(session);
                    throw;
                }

                stacked = (short)Math.Clamp(now.Value - stack.Item.Amount, 0, moved);
            }

            if (stacked < moved)
            {
                await itemDelivery.ReturnConsumedAsync(session.Character, source, (short)(moved - stacked));
            }

            if (stacked == 0)
            {
                return null;
            }

            if (!inventory.ContainsKey(source.ItemInstanceId))
            {
                _ = await inventoryItemInstanceDao.TryDeleteAsync(source.Id);
            }

            if (!await saveService.SaveAsync(session) && await UndoDepositAsync(session, warehouse, source, stacked, stack.Item.Id))
            {
                return null;
            }

            RecordDeposit(session, warehouse, source, stacked);
            stack.Item.Amount += stacked;
            await SendSlotAsync(session, warehouse.Type, stack.Item, stack.Slot);
            await session.SendPacketAsync(inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket)
                .GeneratePocketChange(pocket, slot));
            return new Deposit(stack.Item, stacked);
        }

        // The copy goes back rather than the original, whose row and options went with it.
        // A partial amount merges back into the stack still stored, so it needs no row of its own.
        private async Task GiveBackAsync(WarehouseSlots warehouse, short warehouseSlot, IItemInstance taken, bool written,
            bool whole)
        {
            if (written || await itemInstanceDao.TryInsertOrUpdateAsync(taken) != null || !whole)
            {
                // A failed return leaves the taken amount in its own row rather than in the warehouse.
                await warehouseHub.ReturnWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, warehouseSlot,
                    GameObjectMapper.ToItemInstanceDto(taken)).OrThrowAsync();
            }
        }

        // A deposit the bag's save refused is taken back out of the warehouse and returned to the bag. When the
        // warehouse will not give it up, it stays there and the bag keeps it gone, which the next save stores, so
        // the deposit stands.
        private async Task<bool> UndoDepositAsync(ClientSession session, WarehouseSlots warehouse, InventoryItemInstance source,
            short amount, Guid storedId)
        {
            var link = (await warehouseHub.GetWarehouseItems(null, warehouse.OwnerId, warehouse.Type, null))
                .FirstOrDefault(l => l.ItemInstance?.Id == storedId);
            if (link == null || !await warehouseHub.TakeWarehouseItemAsync(link.WarehouseItemId, amount))
            {
                logger.LogError(logLanguage[LogLanguageKey.DEPOSIT_NOT_UNDONE], session.Character.CharacterId,
                    source.ItemInstance.ItemVNum, amount, storedId);
                return false;
            }

            await itemDelivery.ReturnConsumedAsync(session.Character, source, amount);
            return true;
        }

        private async Task<short?> StoredAmountAsync(WarehouseSlots warehouse, Guid linkId)
        {
            try
            {
                var link = (await warehouseHub.GetWarehouseItems(null, warehouse.OwnerId, warehouse.Type, null))
                    .FirstOrDefault(l => l.WarehouseItemId == linkId);
                var instance = link?.ItemInstance == null ? null
                    : await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == link.ItemInstance.Id);
                return instance?.Amount;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // A family member can move or take the copy before it is read back. Only taking it out of the
        // warehouse deletes the copy's row, so a missing row means it was stored.
        private async Task<bool?> IsStoredAsync(WarehouseSlots warehouse, Guid itemInstanceId)
        {
            try
            {
                return (await warehouseHub.GetWarehouseItems(null, warehouse.OwnerId, warehouse.Type, null))
                        .Any(link => link.ItemInstance?.Id == itemInstanceId)
                    || await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == itemInstanceId) == null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<IItemInstance?> WithdrawAsync(ClientSession session, WarehouseSlots warehouse, short warehouseSlot,
            short amount)
        {
            var stored = (await GetItemsAsync(warehouse.OwnerId, warehouse.Type)).FirstOrDefault(s => s.Slot == warehouseSlot);
            if (stored.Item == null || amount <= 0 || amount > stored.Item.Amount)
            {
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
            // Taking the original deletes its options, so the copy is written with its own first.
            var written = taken is WearableInstance;
            if (written && (await itemInstanceDao.TryInsertOrUpdateAsync(taken) == null
                    || !await CopyOptionsAsync(stored.Item.Id, taken)))
            {
                _ = await itemInstanceDao.TryDeleteAsync(taken.Id);
                return null;
            }

            if (!await warehouseHub.TakeWarehouseItemAsync(stored.LinkId, amount))
            {
                if (written)
                {
                    _ = await itemInstanceDao.TryDeleteAsync(taken.Id);
                }

                return null;
            }

            var placed = inventoryService.PlaceItem(session.Character,
                InventoryItemInstance.Create(taken, session.Character.CharacterId));
            if (placed is not { Count: > 0 })
            {
                await GiveBackAsync(warehouse, warehouseSlot, taken, written, whole);
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
                return null;
            }

            // The warehouse no longer holds it, so a bag the database will not save hands it back.
            if (!await saveService.SaveAsync(session))
            {
                if (session.Character.Inventory.TryUndoPlacement(placed))
                {
                    // Taking a placement back empties the stack it made, which is this copy.
                    taken.Amount = amount;
                    await GiveBackAsync(warehouse, warehouseSlot, taken, written, whole);
                    return null;
                }

                logger.LogError(logLanguage[LogLanguageKey.WITHDRAWAL_NOT_SAVED], session.Character.CharacterId,
                    taken.ItemVNum, amount, warehouseSlot);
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

        public async Task MoveAsync(ClientSession session, WarehouseSlots warehouse, short sourceSlot, short amount,
            short destinationSlot)
        {
            var items = await GetItemsAsync(warehouse.OwnerId, warehouse.Type);
            var source = items.FirstOrDefault(s => s.Slot == sourceSlot);
            var destination = items.FirstOrDefault(s => s.Slot == destinationSlot);
            if (source.Item == null || sourceSlot == destinationSlot || amount <= 0 || amount > source.Item.Amount
                || destinationSlot < 0 || destinationSlot >= warehouse.Size)
            {
                return;
            }

            if (destination.Item != null && CanStack(source.Item, destination.Item))
            {
                var merged = await warehouseHub.MergeWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, sourceSlot,
                    destinationSlot, amount, worldConfiguration.Value.MaxItemAmount);
                if (merged <= 0)
                {
                    return;
                }

                destination.Item.Amount += merged;
                source.Item.Amount -= merged;
                await SendSlotAsync(session, warehouse.Type, destination.Item, destinationSlot);
                await SendSlotAsync(session, warehouse.Type, source.Item.Amount > 0 ? source.Item : null, sourceSlot);
                return;
            }

            if (destination.Item == null && amount < source.Item.Amount)
            {
                var split = (IItemInstance)source.Item.Clone();
                split.Id = Guid.NewGuid();
                split.Amount = amount;
                if (await itemInstanceDao.TryInsertOrUpdateAsync(split) == null)
                {
                    return;
                }

                if (!await warehouseHub.SplitWarehouseItemAsync(warehouse.OwnerId, warehouse.Type,
                        sourceSlot, destinationSlot, GameObjectMapper.ToItemInstanceDto(split)))
                {
                    _ = await itemInstanceDao.TryDeleteAsync(split.Id);
                    return;
                }

                source.Item.Amount -= amount;
                await SendSlotAsync(session, warehouse.Type, split, destinationSlot);
                await SendSlotAsync(session, warehouse.Type, source.Item, sourceSlot);
                return;
            }

            if (!await warehouseHub.MoveWarehouseItemAsync(warehouse.OwnerId, warehouse.Type, sourceSlot, destinationSlot))
            {
                return;
            }

            await SendSlotAsync(session, warehouse.Type, source.Item, destinationSlot);
            await SendSlotAsync(session, warehouse.Type, destination.Item, sourceSlot);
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
        private async Task<bool> CopyOptionsAsync(Guid fromItemInstanceId, IItemInstance copy)
        {
            if (copy is not WearableInstance wearable)
            {
                return true;
            }

            if (!await shellOptionService.CopyAsync(fromItemInstanceId, copy.Id))
            {
                return false;
            }

            await shellOptionService.ReloadAsync(wearable);
            return true;
        }
    }
}
