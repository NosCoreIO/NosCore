//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.ClientPackets.Relations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Friend
{
    public class FinsPacketHandler(IFriendRequestService friendRequests)
        : PacketHandler<FinsPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FinsPacket finsPacket, ClientSession session) =>
            friendRequests.RequestAsync(session, finsPacket);
    }
}
