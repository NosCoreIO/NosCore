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
    public class FdelPacketHandler(IFriendRequestService friendRequests)
        : PacketHandler<FdelPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FdelPacket fdelPacket, ClientSession session) =>
            friendRequests.DeleteAsync(session, fdelPacket.CharacterId);
    }
}
