//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Friend
{
    public class FlCommandPacketHandler(IFriendRequestService friendRequests)
        : PacketHandler<FlCommandPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FlCommandPacket flPacket, ClientSession session) =>
            friendRequests.InviteAsync(session, flPacket.CharacterName ?? string.Empty);
    }
}
