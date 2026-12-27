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
    public class FamilyDisbandPacketHandler(IFamilyFoundationService familyFoundationService)
        : PacketHandler<FamilyDismissPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FamilyDismissPacket packet, ClientSession session) =>
            familyFoundationService.DisbandAsync(session);
    }
}
