//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SheepFarmService;

namespace NosCore.PacketHandlers.Game
{
    public class SheepFarmJoinPacketHandler(ISheepFarmService sheepFarmService) : PacketHandler<SheepFarmJoinPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SheepFarmJoinPacket packet, ClientSession session) =>
            sheepFarmService.SignUpAsync(session);
    }
}
