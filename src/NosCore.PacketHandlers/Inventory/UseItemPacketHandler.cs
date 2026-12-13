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
    public class UseItemPacketHandler(IItemUseService itemUse) : PacketHandler<UseItemPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(UseItemPacket useItemPacket, ClientSession clientSession) =>
            itemUse.UseAsync(clientSession, useItemPacket);
    }
}
