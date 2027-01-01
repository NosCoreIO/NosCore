//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class PdtClosePacketHandler(IProductionService productionService) : PacketHandler<PdtClosePacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(PdtClosePacket packet, ClientSession clientSession)
        {
            productionService.CloseCooking(clientSession);
            return Task.CompletedTask;
        }
    }
}
