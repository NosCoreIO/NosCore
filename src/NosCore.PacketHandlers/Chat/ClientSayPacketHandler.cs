//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using System;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Chat
{
    public class ClientSayPacketHandler(IPenaltyService penaltyService, IBlacklistCacheService blacklistCache,
            ISessionRegistry sessionRegistry) : PacketHandler<ClientSayPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ClientSayPacket clientSayPacket, ClientSession session)
        {
            var character = session.Character;
            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                await character.MapInstance.SendPacketAsync(
                    character.GenerateSayi(SayColorType.BubbleOnly, Game18NConstString.IAmUnderPenalty));
                return;
            }

            var deaf = await blacklistCache.GetChannelsBlockingAsync(sessionRegistry,
                character.MapInstance.MapInstanceId, character.CharacterId);
            deaf.Add(session.ConnectedChannel.Id);
            await character.MapInstance.SendPacketAsync(character.GenerateSay(new SayPacket
            {
                Message = clientSayPacket.Message,
                Type = SayColorType.Default
            }), new EveryoneExcept(deaf));
        }
    }
}
