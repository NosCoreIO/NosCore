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
    public class MJoinPacketHandler(IMinilandVisitService minilandVisitService)
        : PacketHandler<MJoinPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(MJoinPacket mJoinPacket, ClientSession session) =>
            minilandVisitService.JoinAsync(session, mJoinPacket.Type, mJoinPacket.VisualId);
    }
}
