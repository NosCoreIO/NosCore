//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Chat;

namespace NosCore.PacketHandlers.Chat
{
    // The client has taken its own bubble down; an announcement after this one is no longer relayed.
    public class ClientBubbleEndPacketHandler : PacketHandler<ClientBubbleEndPacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(ClientBubbleEndPacket packet, ClientSession session)
        {
            session.Character.SpeechBubble = null;
            return Task.CompletedTask;
        }
    }
}
