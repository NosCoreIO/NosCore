//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Player;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.NoAction
{
    public class BpClosePacketHandler : PacketHandler<BpClosePacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override Task ExecuteAsync(BpClosePacket packet, ClientSession clientSession)
        {
            return Task.CompletedTask;
        }
    }
}
