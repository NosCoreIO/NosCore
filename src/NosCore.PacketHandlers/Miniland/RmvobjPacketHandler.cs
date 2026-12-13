//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Miniland;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Miniland
{
    public class RmvobjPacketHandler(IMinilandObjectService minilandObjects) : PacketHandler<RmvobjPacket>,
        IWorldPacketHandler
    {
        public override Task ExecuteAsync(RmvobjPacket rmvobjPacket, ClientSession clientSession) =>
            minilandObjects.RemoveAsync(clientSession, rmvobjPacket.Slot);
    }
}
