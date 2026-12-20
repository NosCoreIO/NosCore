//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.SpecialistCardService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RefillSpecialistPointsHandler(IClock clock, ISessionRegistry sessionRegistry,
        IOptions<WorldConfiguration> worldConfiguration)
    {
        [UsedImplicitly]
        public async Task Handle(RefillSpecialistPointsMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.PacketLock.AcquireAsync())
                {
                    if (session.HasPlayerEntity && session.Character.RefillSpPointsIfDue(now, worldConfiguration))
                    {
                        await session.SendPacketAsync(session.Character.GenerateSpPoint(worldConfiguration));
                    }
                }
            }
        }
    }
}
