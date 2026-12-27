//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.PacketHandlers.Family
{
    public class FamilyKeeperPacketHandler(IFamilyManagementService familyManagementService)
        : FamilyRequestHandler<FamilyKeeperPacket>, IWorldPacketHandler
    {
        protected override Task ExecuteInFamilyAsync(FamilyKeeperPacket packet, ClientSession session) =>
            packet.Action switch
            {
                FamilyKeeperAction.Appointment => familyManagementService.ChangeAuthorityAsync(session, packet.CharacterName, FamilyAuthority.Manager),
                FamilyKeeperAction.Dismiss => familyManagementService.DismissKeeperAsync(session, packet.CharacterName),
                _ => Task.CompletedTask
            };
    }
}
