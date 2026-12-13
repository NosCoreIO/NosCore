//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Raid
{
    public class RdPacketHandler(IRaidService raidService) : PacketHandler<RdPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RdPacket packet, ClientSession session)
        {
            return packet.Type switch
            {
                // The leader names who to invite; the invited player answers with the leader's id.
                RdPacketType.Join when packet.Parameter == null && session.Character.Group.Raid != null =>
                    raidService.InviteAsync(session, packet.CharacterId),
                RdPacketType.Join => raidService.JoinAsync(session, packet.CharacterId),
                RdPacketType.Leave => raidService.LeaveAsync(session),
                RdPacketType.Kick => raidService.KickAsync(session, packet.CharacterId),
                RdPacketType.Disband => raidService.DisbandAsync(session),
                _ => Task.CompletedTask
            };
        }
    }
}
