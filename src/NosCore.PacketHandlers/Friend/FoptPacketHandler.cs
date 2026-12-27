//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.Relations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Friend
{
    public class FoptPacketHandler(ICharacterOptionService characterOptions)
        : PacketHandler<FoptPacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(FoptPacket foptPacket, ClientSession session) =>
            characterOptions.RejectFriendRequestsAsync(session, foptPacket.RejectFriendRequests);
    }
}
