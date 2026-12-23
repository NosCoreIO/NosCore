//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MovementService;
using NosCore.Packets.ClientPackets.Movement;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Movement
{
    public class PreqPacketHandler(IPortalRequestService portalRequest) : PacketHandler<PreqPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(PreqPacket packet, ClientSession session) =>
            portalRequest.UseAsync(session, confirmed: packet.Parameter == 1);
    }
}
