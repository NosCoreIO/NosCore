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
    public class CreateFamilyPacketHandler(IFamilyFoundationService familyFoundationService)
        : PacketHandler<CreateFamilyPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CreateFamilyPacket packet, ClientSession session) =>
            familyFoundationService.CreateAsync(session, packet.FamilyName);
    }
}
