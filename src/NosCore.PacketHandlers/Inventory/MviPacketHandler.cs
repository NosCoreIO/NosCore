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

namespace NosCore.PacketHandlers.Inventory
{
    public class MviPacketHandler(IMinilandService minilandService) : PacketHandler<MviPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MviPacket mviPacket, ClientSession clientSession)
        {
            // A placed miniland object is found by its slot, so it stays where it is until it is picked up.
            var inventory = clientSession.Character.InventoryService;
            var pocket = (NoscorePocketType)mviPacket.InventoryType;
            if (new[] { mviPacket.Slot, mviPacket.DestinationSlot }.Any(slot => inventory.LoadBySlotAndType(slot, pocket) is { } held
                    && minilandService.IsPlaced(clientSession.Character.CharacterId, held.Id)))
            {
                return;
            }

            // actually move the item from source to destination
            clientSession.Character.InventoryService.TryMoveItem((NoscorePocketType)mviPacket.InventoryType, mviPacket.Slot,
                mviPacket.Amount,
                mviPacket.DestinationSlot, out var previousInventory, out var newInventory);
            await clientSession.SendPacketAsync(
                newInventory.GeneratePocketChange(mviPacket.InventoryType, mviPacket.DestinationSlot));
            await clientSession.SendPacketAsync(previousInventory.GeneratePocketChange(mviPacket.InventoryType, mviPacket.Slot));
        }
    }
}
