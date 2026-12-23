//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.InventoryService;

// Moves items and gold between a character and rows kept elsewhere (a warehouse, a parcel box, the bazaar). Both sides
// are stored in one transaction, so a refusal, a failed save or a stopped channel leaves everything where it was.
public interface IBagTransferService
{
    // Takes the amount and the gold from the character and runs store, which writes the other side.
    Task<bool> TakeOutAsync(ClientSession session, InventoryItemInstance source, short amount, Func<Task<bool>> store, long gold = 0);

    // Runs take, which writes the other side and answers what the character gets, or null to refuse.
    Task<BagTransfer> PutInAsync(ClientSession session, Func<Task<BagArrival?>> take);
}

// Gold is negative when the character pays; an arrival without an item brings gold only.
public record BagArrival(IItemInstance? Item, long Gold = 0);

public enum BagTransferState
{
    Refused,
    NoRoom,
    Stored
}

public record BagTransfer(BagTransferState State, IReadOnlyList<PlacedStack> Placed);
