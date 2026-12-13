//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Packets.ClientPackets.Drops;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Inventory
{
    public class GetPacketHandler(IMapItemPickUpService pickUpService) : PacketHandler<GetPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(GetPacket getPacket, ClientSession clientSession) =>
            pickUpService.PickUpAsync(clientSession, getPacket);
    }
}
