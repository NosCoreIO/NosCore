//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.TattooSwitchService;
using NosCore.Packets.ClientPackets.Player;

namespace NosCore.PacketHandlers.Game
{
    public class TchangePacketHandler(ITattooSwitchService tattooSwitchService)
        : PacketHandler<TchangePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(TchangePacket packet, ClientSession session)
        {
            var packets = await tattooSwitchService.SwitchAsync(session.Character, packet.Type, packet.TattooVNum, packet.Choice);
            if (packets.Count > 0)
            {
                await session.SendPacketsAsync(packets);
            }
        }
    }
}
