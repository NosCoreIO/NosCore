//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WarehouseService
{
    public readonly record struct WarehouseSlots(long OwnerId, WarehouseType Type, int Size);

    public readonly record struct StoredItem(short Slot, IItemInstance Item);

    // Amount is what left the bag, which a stack near its cap can make less than was asked for.
    public readonly record struct Deposit(IItemInstance Stored, short Amount);

    public interface IWarehouseTransferService
    {
        Task<List<StoredItem>> GetItemsAsync(long ownerId, WarehouseType warehouseType);

        // The stored items, after taking out every timed item whose usage time ran out while stored.
        Task<List<StoredItem>> OpenItemsAsync(ClientSession session, long ownerId, WarehouseType warehouseType);

        Task<IItemInstance?> GetItemAsync(long ownerId, WarehouseType warehouseType, short warehouseSlot);

        Task<Deposit?> DepositAsync(ClientSession session, WarehouseSlots warehouse, PocketType pocket, short slot,
            short amount, short warehouseSlot);

        Task<IItemInstance?> WithdrawAsync(ClientSession session, WarehouseSlots warehouse, short warehouseSlot, short amount);

        Task MoveAsync(ClientSession session, WarehouseSlots warehouse, short sourceSlot, short amount, short destinationSlot);

        Task SortAsync(WarehouseSlots warehouse);

        Task SendSlotAsync(ClientSession session, WarehouseType warehouseType, IItemInstance? item, short slot);
    }
}
