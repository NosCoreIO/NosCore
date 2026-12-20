//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Inventory;
using System.Threading.Tasks;
using NosCore.GameObject.Services.MinilandService;
using System.Linq;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.PacketHandlers.Inventory
{
    public class MviPacketHandler(IInventoryService inventoryService, IMinilandService minilandService) : PacketHandler<MviPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MviPacket mviPacket, ClientSession clientSession)
        {
            // An installed object is found by its slot, so it stays where it is until it is taken down.
            var inventory = clientSession.Character.Inventory;
            var pocket = (NoscorePocketType)mviPacket.InventoryType;
            if (new[] { mviPacket.Slot, mviPacket.DestinationSlot }.Any(slot => inventory.LoadBySlotAndType(slot, pocket) is { } held
                    && minilandService.IsInstalled(clientSession.Character.CharacterId, held)))
            {
                return;
            }

            // actually move the item from source to destination
            inventoryService.TryMoveItem(clientSession.Character, (NoscorePocketType)mviPacket.InventoryType, mviPacket.Slot,
                mviPacket.Amount,
                mviPacket.DestinationSlot, out var previousInventory, out var newInventory);
            await clientSession.SendPacketAsync(
                newInventory.GeneratePocketChange(mviPacket.InventoryType, mviPacket.DestinationSlot));
            await clientSession.SendPacketAsync(previousInventory.GeneratePocketChange(mviPacket.InventoryType, mviPacket.Slot));
        }
    }
}
