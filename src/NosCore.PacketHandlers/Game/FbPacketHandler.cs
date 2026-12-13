//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Event;

namespace NosCore.PacketHandlers.Game
{
    // The Rainbow Battle team window's leave button, already confirmed by the client.
    public class FbPacketHandler(IInstanceExitService instanceExitService)
        : PacketHandler<FbPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(FbPacket packet, ClientSession session) =>
            session.Character.RainbowBattleTeam == null
                ? Task.CompletedTask
                : instanceExitService.LeaveAsync(session);
    }
}
