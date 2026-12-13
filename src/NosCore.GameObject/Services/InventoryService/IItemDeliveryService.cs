//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IItemDeliveryService
    {
        // Puts the item in the player's inventory, or in their parcel box when it does not fit.
        // Returns false when it went to the parcel box.
        Task<bool> DeliverAsync(PlayerComponentBundle player, IItemInstance item);

        // As above, but an item that does not fit is either sent to the parcel box or refused with a full-bag line,
        // and received, when given, replaces the line naming the item. Returns whether it landed in the inventory.
        Task<bool> DeliverAsync(PlayerComponentBundle player, IItemInstance item, ItemOverflow overflow,
            IPacket? received = null);

        // Gives back an amount taken with TryConsume, refreshing its old slot and wherever it went;
        // when the inventory has no room it goes to the parcel box.
        Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount);
    }
}
