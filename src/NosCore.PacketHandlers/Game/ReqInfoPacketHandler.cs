//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EntityInfoService;
using NosCore.Packets.ServerPackets.Entities;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public sealed class ReqInfoPacketHandler(IEntityInfoService entityInfo) : PacketHandler<ReqInfoPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ReqInfoPacket packet, ClientSession session) =>
            entityInfo.SendAsync(session, packet.ReqType, packet.TargetVNum, packet.MateVNum);
    }
}
