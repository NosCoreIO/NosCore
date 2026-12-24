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

// The one way for what a character holds to change together with something stored elsewhere (a warehouse, a parcel box,
// the bazaar, a family). A refusal or a failed save leaves everything where it was, and a stopped server never leaves
// anyone with both sides.
public interface IBagTransferService
{
    // Takes the amount and the gold from the character and runs store, which writes the other side in the same transaction.
    Task<bool> TakeOutAsync(ClientSession session, InventoryItemInstance source, short amount, Func<Task<bool>> store, long gold = 0);

    // Runs take, which writes the other side in the same transaction and answers what the character gets, or null to refuse.
    Task<BagTransfer> PutInAsync(ClientSession session, Func<Task<BagArrival?>> take);

    // For what another server stores or what cannot be taken back. The payment is stored as made before buy runs, and is
    // returned when buy answers false.
    Task<bool> PayThenAsync(ClientSession session, Payment payment, Func<Task<bool>> buy);
}

public record Payment(long Gold = 0, InventoryItemInstance? Item = null, short Amount = 1);

// Gold is negative when the character pays; an arrival without an item brings gold only.
public record BagArrival(IItemInstance? Item, long Gold = 0);

public enum BagTransferState
{
    Refused,
    NoRoom,
    Stored
}

public record BagTransfer(BagTransferState State, IReadOnlyList<PlacedStack> Placed);
