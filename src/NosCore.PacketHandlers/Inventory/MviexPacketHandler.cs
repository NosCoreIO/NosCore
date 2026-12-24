//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;

namespace NosCore.PacketHandlers.Inventory
{
    public class MviexPacketHandler(IInventoryMoveService inventoryMoves) : PacketHandler<MviexPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MviexPacket packet, ClientSession clientSession)
        {
            if (packet.InventoryType != PocketType.Raid)
            {
                return;
            }

            inventoryMoves.TryMoveItem(clientSession.Character, NoscorePocketType.Raid, packet.Slot, packet.Amount,
                packet.DestinationSlot, out var source, out var destination);
            await clientSession.SendPacketAsync(destination.GeneratePocketChange(PocketType.Raid, packet.DestinationSlot));
            await clientSession.SendPacketAsync(source.GeneratePocketChange(PocketType.Raid, packet.Slot));
        }
    }
}
