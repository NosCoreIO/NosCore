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
    public class FAuthPacketHandler(IFamilyMembershipService familyMembershipService) : FamilyRequestHandler<FAuthPacket>, IWorldPacketHandler
    {
        protected override bool IsForTheHeadOnly => true;

        protected override Task ExecuteInFamilyAsync(FAuthPacket packet, ClientSession session) =>
            familyMembershipService.ChangeRightAsync(session, packet.MemberType, packet.AuthorityId, packet.Value);
    }
}
