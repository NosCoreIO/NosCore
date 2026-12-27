//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Algorithm.MinilandPointService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ServerPackets.Miniland;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService
{
    public static class MinilandDay
    {
        public static async Task StartMinilandDayIfDueAsync(this PlayerComponentBundle owner, Miniland miniland, Instant now,
            IMinilandPointService points, IPenaltyService penaltyService)
        {
            if (miniland.RefreshDailyPoints(now, points) is not { } earned)
            {
                return;
            }

            await owner.SendPacketAsync(new MinilandPointPacket { MinilandPoint = miniland.MinilandPoint, Unknown = 100 });
            await owner.SendPacketAsync(miniland.GenerateMlvisit());
            if (earned > 0)
            {
                await owner.GainReputationAsync(penaltyService, earned);
            }
        }
    }
}
