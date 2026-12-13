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
    public class AddobjPacketHandler(IMinilandObjectService minilandObjects) : PacketHandler<AddobjPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(AddobjPacket addobjPacket, ClientSession clientSession) =>
            minilandObjects.AddAsync(clientSession, addobjPacket.Slot, addobjPacket.PositionX, addobjPacket.PositionY);
    }
}
