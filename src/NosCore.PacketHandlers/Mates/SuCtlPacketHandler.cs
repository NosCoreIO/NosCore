//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets.Mates;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Mates
{
    public class SuCtlPacketHandler(IMateControlService mateControlService, ISessionRegistry sessionRegistry)
        : PacketHandler<SuCtlPacket>, IWorldPacketHandler
    {
        public override bool OwesAnAnswer => false;

        public override async Task ExecuteAsync(SuCtlPacket packet, ClientSession session)
        {
            foreach (var order in packet.Mates ?? [])
            {
                if (order == null || session.Character.SkillTarget(sessionRegistry, order.TargetType, order.TargetId) is not { } target)
                {
                    continue;
                }

                await mateControlService.AttackAsync(session.Character, order.MateTransportId, target);
            }
        }
    }
}
