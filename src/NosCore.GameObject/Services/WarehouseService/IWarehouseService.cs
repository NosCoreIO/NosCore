//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WarehouseService
{
    public interface IWarehouseService
    {
        int GetMaxSlots(WarehouseType warehouseType);

        // Brings what an account's characters still store in miniland warehouses of their own into the shared one.
        // What finds no free slot below size stays where it is until there is room.
        Task<bool> ShareAsync(long characterId, int size);

        Task<List<WarehouseLink>> GetItemsAsync(Guid? id, long? ownerId, WarehouseType warehouseType, byte? slot);

        Task<List<WarehouseItem>> GetWarehouseItemsAsync(long ownerId, WarehouseType warehouseType);

        Task<WarehouseItem?> GetItemBySlotAsync(long ownerId, WarehouseType warehouseType, short slot);

        Task<short?> GetFreeSlotAsync(long ownerId, WarehouseType warehouseType);

        Task<bool> WithdrawItemAsync(Guid id);

        // Named by the item rather than by its row, since two rows swap their items when a player swaps two slots.
        Task<bool> DiscardItemAsync(Guid itemInstanceId);

        // Writes in the caller's transaction, so the item leaves the bag and reaches the warehouse together.
        Task<bool> DepositItemAsync(long ownerId, WarehouseType warehouseType, ItemInstanceDto? itemInstance, short slot);

        Task<bool> DepositItemAsync(long ownerId, WarehouseType warehouseType, IItemInstance itemInstance);

        Task<bool> MoveItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot);

        // Packs the items from slot 0 in the order given, or changes nothing when they are no longer the ones stored.
        Task<bool> SortItemsAsync(long ownerId, WarehouseType warehouseType, List<Guid> itemInstanceIds);

        // Like a deposit, it writes in the caller's transaction.
        Task<bool> TakeItemAsync(Guid itemInstanceId, short amount);

        Task<bool> SplitItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot, ItemInstanceDto split);

        // Adds the whole amount to the stack already in the slot, or nothing when it does not fit. Like a deposit, it
        // writes in the caller's transaction.
        Task<bool> StackItemAsync(long ownerId, WarehouseType warehouseType, short slot, short itemVNum, short amount, short maxAmount);

        Task<short> MergeItemAsync(long ownerId, WarehouseType warehouseType, short sourceSlot, short destinationSlot, short amount, short maxAmount);
    }
}
