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
using NosCore.Shared.Enumerations;

namespace NosCore.PacketHandlers.Game
{
    // The skill button of the Bushi King Defence raid. Pressed with nothing selected it names no target, and
    // what that does is not known.
    public class TorisPacketHandler(IBushiKingDefenceService bushiKingDefenceService) : PacketHandler<TorisPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(TorisPacket packet, ClientSession session) =>
            packet.TargetId is { } targetId
                ? bushiKingDefenceService.UseSkillAsync(session, (VisualType)packet.TargetVisualType, targetId)
                : Task.CompletedTask;
    }
}
