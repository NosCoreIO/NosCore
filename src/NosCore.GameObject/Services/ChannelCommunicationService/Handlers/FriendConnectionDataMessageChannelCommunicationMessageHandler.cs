//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class FriendConnectionDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry)
        : ChannelCommunicationMessageHandler<FriendConnectionData>
    {
        public override Task Handle(FriendConnectionData data)
        {
            var friendIds = data.FriendIds.ToHashSet();
            return Task.WhenAll(sessionRegistry.GetSessions(s => s.HasSelectedCharacter && friendIds.Contains(s.Character.CharacterId))
                .Select(TellAsync));

            async Task TellAsync(ClientSession session)
            {
                // A refresh that read the list before this change must reach the player first.
                using var packets = await session.PacketLock.AcquireUnlessHeldAsync();
                if (session.HasSelectedCharacter && session.TryGetCharacter(out var friend) && friendIds.Contains(friend.CharacterId))
                {
                    await session.SendPacketsAsync(StatusPackets(data, friend));
                }
            }
        }

        private static IEnumerable<IPacket> StatusPackets(FriendConnectionData data, PlayerComponentBundle friend)
        {
            if (data is { IsConnected: true, Name: { } name })
            {
                yield return new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = friend.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.IsOnline,
                    ArgumentType = 1,
                    Game18NArguments = { name }
                };
            }

            yield return new FinfoPacket
            {
                FriendList =
                [
                    new FinfoSubPackets
                    {
                        CharacterId = data.CharacterId,
                        IsConnected = data.IsConnected,
                        CharacterName = data.Name
                    }
                ]
            };
        }
    }
}
