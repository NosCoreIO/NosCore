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
    public class BushiKingJoinPacketHandler(IBushiKingDefenceService bushiKingDefenceService) : PacketHandler<BushiKingJoinPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BushiKingJoinPacket packet, ClientSession session) =>
            bushiKingDefenceService.SignUpAsync(session);
    }
}
