//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Raid
{
    public class RdPacketHandler(IRaidTeamService raidTeams) : PacketHandler<RdPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RdPacket packet, ClientSession session)
        {
            return packet.Type switch
            {
                // The leader names who to invite; the invited player answers with the leader's id.
                RdPacketType.Join when packet.Parameter == null && session.Character.Group.Raid != null =>
                    raidTeams.InviteAsync(session, packet.CharacterId),
                RdPacketType.Join => raidTeams.JoinAsync(session, packet.CharacterId),
                // A raid under way is left by its exit button, not through the team window.
                RdPacketType.Leave when session.Character.Group.RaidRun != null =>
                    session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.OnlyUseOnGeneralMap)),
                RdPacketType.Leave => raidTeams.LeaveAsync(session),
                RdPacketType.Kick => raidTeams.KickAsync(session, packet.CharacterId, packet.Parameter != null),
                RdPacketType.Disband => raidTeams.DisbandAsync(session),
                _ => Task.CompletedTask
            };
        }
    }
}
