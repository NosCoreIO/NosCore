//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Inventory
{
    public class BiPacketHandler(IItemDestroyService itemDestroy) : PacketHandler<BiPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BiPacket bIPacket, ClientSession clientSession) =>
            itemDestroy.DestroyAsync(clientSession, bIPacket.PocketType, bIPacket.Slot, bIPacket.Option);
    }
}
