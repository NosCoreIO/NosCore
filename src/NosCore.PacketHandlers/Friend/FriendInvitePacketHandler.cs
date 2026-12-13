//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.ClientPackets.Commands;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Friend
{
    public class FriendInvitePacketHandler(IFriendRequestService friendRequests)
        : PacketHandler<FriendInvitePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FriendInvitePacket packet, ClientSession session) =>
            friendRequests.InviteAsync(session, packet.CharacterName);
    }
}
