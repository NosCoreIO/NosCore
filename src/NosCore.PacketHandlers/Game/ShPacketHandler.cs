//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Packets.ClientPackets.SheepFarm;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SheepFarmService;

namespace NosCore.PacketHandlers.Game
{
    // The client repeats the packet about three times a second while the player keeps at a target.
    public class ShPacketHandler(ISheepFarmService sheepFarmService) : PacketHandler<ShPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ShPacket packet, ClientSession session) =>
            sheepFarmService.CatchAsync(session, packet.TargetVisualType, packet.TargetId);
    }
}
