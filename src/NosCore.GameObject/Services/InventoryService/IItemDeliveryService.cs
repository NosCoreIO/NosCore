//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IItemDeliveryService
    {
        // For what the player has won or paid for, and could not get a second time. It always arrives: in the inventory, or
        // in the parcel box, a full one included, when it does not fit or the player is leaving.
        Task GiveAsync(PlayerComponentBundle player, IItemInstance item);

        // As above, with this line, or none, in place of the one naming the item.
        Task GiveAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line);

        // For entry items already taken from the bag. A full bag must not lead to a second copy.
        Task RefundEntryAsync(PlayerComponentBundle player, IItemInstance item);

        // For what the player can come back for. False, with a full-bag line, when it does not fit in the inventory:
        // nothing may have been taken for it yet.
        Task<bool> OfferAsync(PlayerComponentBundle player, IItemInstance item, IPacket? line = null);

        // For a group of items the player can come back for. Check before starting other work,
        // then put all of them in the bag or none. The caller announces the changed slots.
        bool CanOfferAll(PlayerComponentBundle player, IReadOnlyCollection<IItemInstance> items);
        IReadOnlyList<InventoryItemInstance>? TryOfferAll(PlayerComponentBundle player, IReadOnlyCollection<IItemInstance> items);

        // Whether the inventory and the parcel box have places for every one of the items; tells the player when not.
        // Asked before a prize is drawn or its price taken.
        Task<bool> HasRoomForAsync(PlayerComponentBundle player, IReadOnlyCollection<IItemInstance> items);

        // Each possible draw must fit on its own. Count the available parcels once for the whole prize.
        Task<bool> HasRoomForEveryDrawAsync(PlayerComponentBundle player, IReadOnlyCollection<IReadOnlyCollection<IItemInstance>> draws);

        // Gives back an amount taken with TryConsume, refreshing its old slot and wherever it went;
        // when the inventory has no room it goes to the parcel box.
        Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount, ItemPayment? payment = null);
    }
}
