//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ClientPackets.Commands;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Family
{
    public class FamilyDeputyPacketHandler(IFamilyManagementService familyManagementService)
        : FamilyRequestHandler<FamilyDeputyPacket>, IWorldPacketHandler
    {
        protected override Task ExecuteInFamilyAsync(FamilyDeputyPacket packet, ClientSession session) =>
            familyManagementService.ChangeDeputyAsync(session, packet.CharacterName, packet.ReplacedCharacterName);
    }
}
