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

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    // Refreshes the timers the client shows on each bonus item and item buff in use.
    [UsedImplicitly]
    public sealed class RemindTimedItemsHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(RemindTimedItemsMessage _)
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

                    await session.SendPacketsAsync(session.Character.GenerateTimedItemReminders(now));
                }
            }
        }
    }
}
