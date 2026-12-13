//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Event;

namespace NosCore.PacketHandlers.Battle
{
    public class RevivalPacketHandler(IPlayerRevivalService playerRevivalService)
        : PacketHandler<RevivalPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RevivalPacket packet, ClientSession session) =>
            playerRevivalService.AnswerAsync(session, packet.Type);
    }
}
