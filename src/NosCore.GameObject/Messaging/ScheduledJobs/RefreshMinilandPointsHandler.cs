//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ServerPackets.Miniland;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RefreshMinilandPointsHandler(
        IClock clock,
        ISessionRegistry sessionRegistry,
        IMinilandRegistry minilandRegistry,
        IPenaltyService penaltyService)
    {
        [UsedImplicitly]
        public async Task Handle(RefreshMinilandPointsMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.PacketLock.AcquireAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    if (minilandRegistry.GetByCharacterId(session.Character.CharacterId) is not { } miniland
                        || miniland.RefreshDailyPoints(now) is not { } earned)
                    {
                        continue;
                    }

                    await session.SendPacketAsync(new MinilandPointPacket { MinilandPoint = miniland.MinilandPoint, Unknown = 100 });
                    if (earned > 0)
                    {
                        await session.Character.GainReputationAsync(penaltyService, earned);
                    }
                }
            }
        }
    }
}
