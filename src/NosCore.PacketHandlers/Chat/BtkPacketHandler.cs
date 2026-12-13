//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChatService;
using NosCore.Packets.ClientPackets.Chat;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Chat
{
    public class BtkPacketHandler(IChatService chatService) : PacketHandler<BtkPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BtkPacket btkPacket, ClientSession session) =>
            chatService.TalkToFriendAsync(session, btkPacket.CharacterId, btkPacket.Message);
    }
}
