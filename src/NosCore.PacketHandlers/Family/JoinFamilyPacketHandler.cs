//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ClientPackets.Families;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Family
{
    public class JoinFamilyPacketHandler(IFamilyMembershipService familyMembershipService) : PacketHandler<JoinFamilyPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(JoinFamilyPacket packet, ClientSession session) =>
            familyMembershipService.AnswerInviteAsync(session, packet.Type, packet.CharacterId);
    }
}
