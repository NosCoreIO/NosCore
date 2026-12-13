//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.ClientPackets.Event;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Raid
{
    public class ReinvitePacketHandler(IRaidService raidService) : PacketHandler<ReinvitePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ReinvitePacket packet, ClientSession session) =>
            raidService.ReinviteAsync(session);
    }
}
