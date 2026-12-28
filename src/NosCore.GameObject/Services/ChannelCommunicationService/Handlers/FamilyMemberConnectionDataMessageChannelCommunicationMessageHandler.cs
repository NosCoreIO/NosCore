//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class FamilyMemberConnectionDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry)
        : ChannelCommunicationMessageHandler<FamilyMemberConnectionData>
    {
        public override Task Handle(FamilyMemberConnectionData data)
        {
            var packets = new List<IPacket>();
            if (data.IsConnected && data.Name is { } name && data.Rank is { } rank)
            {
                packets.Add(new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.UserHasLoggedIn,
                    ArgumentType = 17,
                    Game18NArguments = new Game18NArguments(2) { name, (int)rank }
                });
            }

            packets.Add(new GconPacket
            {
                Members = new List<GconSubPacket?> { new() { CharacterId = data.CharacterId, IsConnected = data.IsConnected } }
            });
            return Task.WhenAll(sessionRegistry.GetSessions(ReceivesNotice).Select(TellAsync));

            bool ReceivesNotice(ClientSession session) => session.HasSelectedCharacter
                && session.PlayerIs(player => player.Family?.FamilyId == data.FamilyId && player.CharacterId != data.CharacterId);

            async Task TellAsync(ClientSession session)
            {
                // A member list already being read still holds the previous connection status.
                using var turn = await session.PacketLock.AcquireUnlessHeldAsync();
                if (ReceivesNotice(session))
                {
                    await session.SendPacketsAsync(packets);
                }
            }
        }
    }
}
