//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.Packets.ClientPackets.Relations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Friend
{
    public class BlInsPackettHandler(IBlacklistRequestService blacklistRequests)
        : PacketHandler<BlInsPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BlInsPacket blinsPacket, ClientSession session) =>
            blacklistRequests.BlacklistAsync(session, blinsPacket);
    }
}
