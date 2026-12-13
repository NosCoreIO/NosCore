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

namespace NosCore.PacketHandlers.Miniland.MinilandObjects
{
    public class UseobjPacketHandler(IMinilandObjectService minilandObjects) : PacketHandler<UseObjPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(UseObjPacket useobjPacket, ClientSession clientSession) =>
            minilandObjects.UseAsync(clientSession, useobjPacket.Slot);
    }
}
