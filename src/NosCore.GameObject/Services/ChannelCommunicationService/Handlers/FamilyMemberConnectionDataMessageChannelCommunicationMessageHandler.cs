//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ServerPackets.Families;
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
            var packet = new GconPacket
            {
                Members = new List<GconSubPacket?> { new() { CharacterId = data.CharacterId, IsConnected = data.IsConnected } }
            };
            return Task.WhenAll(sessionRegistry
                .GetSessions(s => s.HasSelectedCharacter && s.Character.Family?.FamilyId == data.FamilyId
                    && s.Character.CharacterId != data.CharacterId)
                .Select(session => session.SendPacketAsync(packet)));
        }
    }
}
