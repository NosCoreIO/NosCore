//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Chat;

namespace NosCore.PacketHandlers.Chat
{
    // The client announces its own bubble every few seconds; the map is shown the text the server accepted.
    public class ClientBubblePacketHandler(IClock clock, IBlacklistCacheService blacklistCache,
            ISessionRegistry sessionRegistry) : PacketHandler<ClientBubblePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ClientBubblePacket packet, ClientSession session)
        {
            var character = session.Character;
            if (packet.CharacterId != character.VisualId
                || character.GenerateActiveBubble(clock.GetCurrentInstant()) is not { } bubble)
            {
                return;
            }

            var deaf = await blacklistCache.GetChannelsBlockingAsync(sessionRegistry,
                character.MapInstance.MapInstanceId, character.CharacterId);
            await character.MapInstance.SendPacketAsync(bubble, new EveryoneExcept(deaf));
        }
    }
}
