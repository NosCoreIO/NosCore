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
        // Puts the item in the player's inventory, or in their parcel box when it does not fit;
        // when the parcel box is full too, the item is refused.
        Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item);

        // As above, but an item that does not fit is either sent to the parcel box or refused with a full-bag line,
        // and received, when given, replaces the line naming the item.
        Task<DeliveryResult> DeliverAsync(PlayerComponentBundle player, IItemInstance item, ItemOverflow overflow,
            IPacket? received = null);

        // Gives back an amount taken with TryConsume, refreshing its old slot and wherever it went;
        // when the inventory has no room it goes to the parcel box.
        Task ReturnConsumedAsync(PlayerComponentBundle player, InventoryItemInstance source, short amount);

        // Sends an amount of the item to the player's parcel box as a copy of its own, whatever room the bag has.
        Task ReturnToParcelBoxAsync(PlayerComponentBundle player, IItemInstance item, short amount);
    }
}
