//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Core.Concurrency;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.WebApi;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemStorage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WarehouseService
{
    public class WarehouseService(
        IDao<WarehouseItemDto, Guid> warehouseItemDao,
        IDao<WarehouseDto, Guid> warehouseDao,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDaoTransactionScope transactionScope,
        IItemCatalog itemCatalog)
        : IWarehouseService
    {
        // The changes that come through WarehouseHub run one at a time. A channel's deposit does not take this lock: it
        // writes with the character, and the database refuses whichever of two conflicting changes commits last.
        private static readonly AsyncLock Mutations = new();

        private const int DefaultWarehouseSize = 68;
        private const int DefaultFamilyWarehouseSize = 49;

        private async Task<T?> ChangeAsync<T>(Func<Task<T?>> change)
        {
            using var held = await Mutations.AcquireAsync();
            await using var transaction = transactionScope.Begin();
            var result = await change();
            if (!EqualityComparer<T?>.Default.Equals(result, default))
            {
                await transaction.CommitAsync();
            }

            return result;
        }

        public int GetMaxSlots(WarehouseType warehouseType)
        {
            return warehouseType switch
            {
                WarehouseType.FamilyWareHouse => DefaultFamilyWarehouseSize,
                _ => DefaultWarehouseSize
            };
        }

        public async Task<List<WarehouseLink>> GetItemsAsync(Guid? id, long? ownerId, WarehouseType warehouseType, byte? slot)
        {
            if (id == null)
            {
                return (await LoadItemsAsync(ownerId, warehouseType, slot))
                    .Select(entry => ToLink(entry.Item, entry.Instance))
                    .ToList();
            }

            var warehouseItem = await warehouseItemDao.FirstOrDefaultAsync(wi => wi.Id == id.Value);
            var itemInstance = warehouseItem == null
                ? null
                : await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == warehouseItem.ItemInstanceId);
            return warehouseItem == null || itemInstance == null
                ? new List<WarehouseLink>()
                : new List<WarehouseLink> { ToLink(warehouseItem, itemInstance) };
        }

        public async Task<List<WarehouseItem>> GetWarehouseItemsAsync(long ownerId, WarehouseType warehouseType) =>
            (await LoadItemsAsync(ownerId, warehouseType, null))
            .Select(entry => new WarehouseItem
            {
                Id = entry.Item.Id,
                Slot = entry.Item.Slot,
                ItemInstanceId = entry.Item.ItemInstanceId,
                WarehouseId = entry.Item.WarehouseId,
                WarehouseType = warehouseType,
                ItemInstance = entry.Instance
            })
            .ToList();

        // A family warehouse belongs to the family, every other one to a character.
        private static Expression<Func<WarehouseDto, bool>> OwnedBy(long? ownerId, WarehouseType warehouseType)
        {
            var characterId = warehouseType == WarehouseType.FamilyWareHouse ? null : ownerId;
            var familyId = warehouseType == WarehouseType.FamilyWareHouse ? ownerId : null;
            return s => s.Type == warehouseType && s.CharacterId == characterId && s.FamilyId == familyId;
        }

        private async Task<List<(WarehouseItemDto Item, IItemInstanceDto Instance)>> LoadItemsAsync(long? ownerId,
            WarehouseType warehouseType, byte? slot)
        {
            var result = new List<(WarehouseItemDto, IItemInstanceDto)>();
            var warehouseIds = await warehouseDao.Where(OwnedBy(ownerId, warehouseType)).Select(w => w.Id).ToListAsync();
            if (warehouseIds == null || warehouseIds.Count == 0)
            {
                return result;
            }

            foreach (var warehouseItem in (await warehouseItemDao.Where(wi => warehouseIds.Contains(wi.WarehouseId)).ToListAsync()))
            {
                if (slot.HasValue && warehouseItem.Slot != slot.Value)
                {
                    continue;
                }

                var itemInstance = await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == warehouseItem.ItemInstanceId);
                if (itemInstance != null)
                {
                    result.Add((warehouseItem, itemInstance));
                }
            }

            return result;
        }

        private static WarehouseLink ToLink(WarehouseItemDto warehouseItem, IItemInstanceDto itemInstance) => new()
        {
            WarehouseItemId = warehouseItem.Id,
            Slot = warehouseItem.Slot,
            ItemInstance = GameObjectMapper.ToItemInstanceDto(itemInstance)
        };

        public async Task<WarehouseItem?> GetItemBySlotAsync(long ownerId, WarehouseType warehouseType, short slot)
        {
            var items = await GetWarehouseItemsAsync(ownerId, warehouseType);
            return items.FirstOrDefault(i => i.Slot == slot);
        }

        public async Task<short?> GetFreeSlotAsync(long ownerId, WarehouseType warehouseType)
        {
            var items = await GetWarehouseItemsAsync(ownerId, warehouseType);
            var maxSlots = GetMaxSlots(warehouseType);

            return SlotStorageHelper.FindFreeSlot(
                items,
                item => item.Slot,
                maxSlots);
        }

        public async Task<bool> WithdrawItemAsync(Guid id)
        {
            using var held = await Mutations.AcquireAsync();
            return await WithdrawUnlockedAsync(id);
        }

        private async Task<bool> WithdrawUnlockedAsync(Guid id)
        {
            var item = await warehouseItemDao.FirstOrDefaultAsync(s => s.Id == id);
            if (item == null)
            {
                return false;
            }

            if (await warehouseItemDao.TryDeleteAsync(item.Id) == null)
            {
                return false;
            }

            // Once its slot row is gone, an instance or an empty warehouse left behind is unreachable.
            _ = await itemInstanceDao.TryDeleteAsync(item.ItemInstanceId);

            var remainingItemsInWarehouse = await warehouseItemDao.Where(wi => wi.WarehouseId == item.WarehouseId).AnyAsync();
            if (!remainingItemsInWarehouse)
            {
                _ = await warehouseDao.TryDeleteAsync(item.WarehouseId);
            }

            return true;
        }

        public Task<WarehouseItem?> WithdrawItemFromSlotAsync(long ownerId, WarehouseType warehouseType, short slot) =>
            ChangeAsync(() => TakeSlotAsync(ownerId, warehouseType, slot));

        private async Task<WarehouseItem?> TakeSlotAsync(long ownerId, WarehouseType warehouseType, short slot)
        {
            var item = await GetItemBySlotAsync(ownerId, warehouseType, slot);
            if (item == null)
            {
                return null;
            }

            var success = await WithdrawUnlockedAsync(item.Id);
            return success ? item : null;
        }

        public async Task<bool> DepositItemAsync(long ownerId, WarehouseType warehouseType, ItemInstanceDto? itemInstance, short slot)
        {
            if (itemInstance == null)
            {
                return false;
            }

            var existingItem = await GetItemBySlotAsync(ownerId, warehouseType, slot);
            if (existingItem != null)
            {
                return false;
            }

            var item = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == itemInstance.Id);
            if (item == null)
            {
                item = itemInstance;
                item.Id = Guid.NewGuid();
                item = await itemInstanceDao.TryInsertOrUpdateAsync(item);
                if (item == null)
                {
                    return false;
                }
            }

            var existingWarehouse = await warehouseDao.FirstOrDefaultAsync(OwnedBy(ownerId, warehouseType));

            WarehouseDto warehouse;
            if (existingWarehouse != null)
            {
                warehouse = existingWarehouse;
            }
            else
            {
                warehouse = new WarehouseDto
                {
                    CharacterId = warehouseType == WarehouseType.FamilyWareHouse ? null : ownerId,
                    Id = Guid.NewGuid(),
                    FamilyId = warehouseType == WarehouseType.FamilyWareHouse ? ownerId : null,
                    Type = warehouseType,
                };
                if (await warehouseDao.TryInsertOrUpdateAsync(warehouse) is not { } saved)
                {
                    return false;
                }

                warehouse = saved;
            }

            var warehouseItem = new WarehouseItemDto
            {
                Slot = slot,
                Id = Guid.NewGuid(),
                ItemInstanceId = item.Id,
                WarehouseId = warehouse.Id
            };
            return await warehouseItemDao.TryInsertOrUpdateAsync(warehouseItem) != null;
        }

        public async Task<bool> DepositItemAsync(long ownerId, WarehouseType warehouseType, IItemInstance itemInstance)
        {
            using var held = await Mutations.AcquireAsync();
            var freeSlot = await GetFreeSlotAsync(ownerId, warehouseType);
            if (!freeSlot.HasValue)
            {
                return false;
            }

            var dto = GameObjectMapper.ToItemInstanceDto(itemInstance);
            return await DepositItemAsync(ownerId, warehouseType, dto, freeSlot.Value);
        }

        public Task<bool> MoveItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot) =>
            ChangeAsync(() => MoveAsync(ownerId, warehouseType, sourceSlot, destinationSlot));

        private async Task<bool> MoveAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot)
        {
            if (sourceSlot == destinationSlot)
            {
                return false;
            }

            var sourceItem = await GetItemBySlotAsync(ownerId, warehouseType, sourceSlot);
            if (sourceItem == null)
            {
                return false;
            }

            var destinationItem = await GetItemBySlotAsync(ownerId, warehouseType, destinationSlot);

            if (destinationItem != null)
            {
                var sourceWarehouseItem = await warehouseItemDao.FirstOrDefaultAsync(wi => wi.Id == sourceItem.Id);
                var destWarehouseItem = await warehouseItemDao.FirstOrDefaultAsync(wi => wi.Id == destinationItem.Id);

                if (sourceWarehouseItem != null && destWarehouseItem != null)
                {
                    // The rows trade items rather than slots, since no two rows may name one slot even for a moment.
                    (sourceWarehouseItem.ItemInstanceId, destWarehouseItem.ItemInstanceId) =
                        (destWarehouseItem.ItemInstanceId, sourceWarehouseItem.ItemInstanceId);

                    if (await warehouseItemDao.TryInsertOrUpdateAsync(sourceWarehouseItem) == null
                        || await warehouseItemDao.TryInsertOrUpdateAsync(destWarehouseItem) == null)
                    {
                        return false;
                    }
                }
            }
            else
            {
                var warehouseItem = await warehouseItemDao.FirstOrDefaultAsync(wi => wi.Id == sourceItem.Id);
                if (warehouseItem != null)
                {
                    warehouseItem.Slot = destinationSlot;
                    if (await warehouseItemDao.TryInsertOrUpdateAsync(warehouseItem) == null)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public Task<bool> TakeItemAsync(Guid id, short amount) =>
            ChangeAsync(() => TakeAsync(id, amount));

        private async Task<bool> TakeAsync(Guid id, short amount)
        {
            var warehouseItem = await warehouseItemDao.FirstOrDefaultAsync(s => s.Id == id);
            if (warehouseItem == null || amount <= 0)
            {
                return false;
            }

            var instance = await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == warehouseItem.ItemInstanceId);
            if (instance == null || amount > instance.Amount)
            {
                return false;
            }

            if (amount == instance.Amount)
            {
                return await WithdrawUnlockedAsync(id);
            }

            instance.Amount -= amount;
            return await itemInstanceDao.TryInsertOrUpdateAsync(instance) != null;
        }

        public Task<bool> ReturnItemAsync(long ownerId, WarehouseType warehouseType, short slot, ItemInstanceDto itemInstance) =>
            ChangeAsync(() => ReturnAsync(ownerId, warehouseType, slot, itemInstance));

        private async Task<bool> ReturnAsync(long ownerId, WarehouseType warehouseType, short slot, ItemInstanceDto itemInstance)
        {
            var existing = await GetItemBySlotAsync(ownerId, warehouseType, slot);
            if (existing?.ItemInstance != null && existing.ItemInstance.ItemVNum == itemInstance.ItemVNum)
            {
                var stored = await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == existing.ItemInstanceId);
                if (stored != null)
                {
                    stored.Amount += itemInstance.Amount;
                    if (await itemInstanceDao.TryInsertOrUpdateAsync(stored) == null)
                    {
                        return false;
                    }

                    if (stored.Id != itemInstance.Id)
                    {
                        // The returned stack now lives in the stored one; its own row is unreachable.
                        _ = await itemInstanceDao.TryDeleteAsync(itemInstance.Id);
                    }

                    return true;
                }
            }

            if (existing == null)
            {
                return await DepositItemAsync(ownerId, warehouseType, itemInstance, slot);
            }

            var freeSlot = await GetFreeSlotAsync(ownerId, warehouseType);
            return freeSlot.HasValue && await DepositItemAsync(ownerId, warehouseType, itemInstance, freeSlot.Value);
        }

        public async Task<bool> StackItemAsync(long ownerId, WarehouseType warehouseType, short slot, short itemVNum,
            short amount, short maxAmount)
        {
            var stack = await GetItemBySlotAsync(ownerId, warehouseType, slot);
            var instance = stack == null ? null : await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == stack.ItemInstanceId);
            if (instance == null || instance.ItemVNum != itemVNum || !Stacks(instance) || amount <= 0
                || instance.Amount + amount > maxAmount)
            {
                return false;
            }

            instance.Amount += amount;
            return await itemInstanceDao.TryInsertOrUpdateAsync(instance) != null;
        }

        // Channels check this against what they last read, which another member may have changed since.
        private bool Stacks(IItemInstanceDto instance) =>
            itemCatalog.GetItem(instance.ItemVNum)?.Type is NoscorePocketType.Main or NoscorePocketType.Etc;

        // Moves part of one stack onto another of the same item, up to the cap; answers how much moved.
        public Task<short> MergeItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot,
            short destinationSlot, short amount, short maxAmount) =>
            ChangeAsync(() => MergeAsync(ownerId, warehouseType, sourceSlot, destinationSlot, amount, maxAmount));

        private async Task<short> MergeAsync(long ownerId, WarehouseType warehouseType, short sourceSlot,
            short destinationSlot, short amount, short maxAmount)
        {
            if (sourceSlot == destinationSlot || amount <= 0)
            {
                return 0;
            }

            var source = await GetItemBySlotAsync(ownerId, warehouseType, sourceSlot);
            var destination = await GetItemBySlotAsync(ownerId, warehouseType, destinationSlot);
            var from = source == null ? null : await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == source.ItemInstanceId);
            var to = destination == null ? null : await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == destination.ItemInstanceId);
            if (source == null || from == null || to == null || from.ItemVNum != to.ItemVNum
                || from.IsLimited != to.IsLimited || !Stacks(to))
            {
                return 0;
            }

            var moved = (short)Math.Min(Math.Min(amount, from.Amount), maxAmount - to.Amount);
            if (moved <= 0)
            {
                return 0;
            }

            to.Amount += moved;
            if (await itemInstanceDao.TryInsertOrUpdateAsync(to) == null)
            {
                return 0;
            }

            from.Amount -= moved;
            var taken = from.Amount == 0
                ? await WithdrawUnlockedAsync(source.Id)
                : await itemInstanceDao.TryInsertOrUpdateAsync(from) != null;
            return taken ? moved : (short)0;
        }

        public Task<bool> SplitItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot,
            ItemInstanceDto split) =>
            ChangeAsync(() => SplitAsync(ownerId, warehouseType, sourceSlot, destinationSlot, split));

        private async Task<bool> SplitAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot,
            ItemInstanceDto split)
        {
            if (sourceSlot == destinationSlot || await GetItemBySlotAsync(ownerId, warehouseType, destinationSlot) != null)
            {
                return false;
            }

            var source = await GetItemBySlotAsync(ownerId, warehouseType, sourceSlot);
            var instance = source == null ? null : await itemInstanceDao.FirstOrDefaultAsync(i => i.Id == source.ItemInstanceId);
            if (instance == null || split.Amount <= 0 || split.Amount >= instance.Amount || split.ItemVNum != instance.ItemVNum)
            {
                return false;
            }

            instance.Amount -= split.Amount;
            if (await itemInstanceDao.TryInsertOrUpdateAsync(instance) == null)
            {
                return false;
            }

            return await DepositItemAsync(ownerId, warehouseType, split, destinationSlot);
        }
    }
}
