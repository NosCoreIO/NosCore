//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MovementService;
using NosCore.Packets.ClientPackets.Movement;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Movement
{
    public class SitPacketHandler(ISitService sitService) : PacketHandler<SitPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SitPacket sitpacket, ClientSession clientSession) =>
            Task.WhenAll((sitpacket.Users ?? []).OfType<SitSubPacket>()
                .Select(u => sitService.ToggleAsync(clientSession, u.VisualType, u.VisualId)));
    }
}
