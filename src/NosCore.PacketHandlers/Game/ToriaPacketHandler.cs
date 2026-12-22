//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BushiKingDefenceService;

namespace NosCore.PacketHandlers.Game
{
    // The attack button of the Bushi King Defence raid.
    public class ToriaPacketHandler(IBushiKingDefenceService bushiKingDefenceService) : PacketHandler<ToriaPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ToriaPacket packet, ClientSession session) =>
            bushiKingDefenceService.StrikeAsync(session, packet.TargetVisualType, packet.TargetId);
    }
}
