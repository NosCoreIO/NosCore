//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Movement;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public class PulsePacketHandler : PacketHandler<PulsePacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override async Task ExecuteAsync(PulsePacket pulsePacket, ClientSession session)
        {
            session.KeepAlive.LastPulse += 60;
            if (pulsePacket.Tick != session.KeepAlive.LastPulse)
            {
                await session.DisconnectAsync();
            }
        }
    }
}
