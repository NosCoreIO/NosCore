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
    public class FamilyMemberLevelDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry)
        : ChannelCommunicationMessageHandler<FamilyMemberLevelData>
    {
        public override Task Handle(FamilyMemberLevelData data)
        {
            var packet = new GlvPacket
            {
                Members = new List<GlvSubPacket?>
                {
                    new() { CharacterId = data.CharacterId, Level = data.Level, HeroLevel = data.HeroLevel }
                }
            };
            return Task.WhenAll(sessionRegistry
                .GetSessions(s => s.HasSelectedCharacter && s.Character.Family?.FamilyId == data.FamilyId)
                .Select(session => session.SendPacketAsync(packet)));
        }
    }
}
