//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.DodgeMeteorService;

namespace NosCore.PacketHandlers.Game
{
    public class DodgeMeteorJoinPacketHandler(IDodgeMeteorService dodgeMeteorService) : PacketHandler<DodgeMeteorJoinPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(DodgeMeteorJoinPacket packet, ClientSession session) =>
            dodgeMeteorService.SignUpAsync(session);
    }
}
