//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RestartFamilyMissionsHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public Task Handle(RestartFamilyMissionsMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                if (session.Character.Family is { } family && family.RestartDailyMissions(now))
                {
                    await session.SendPacketAsync(session.Character.GenerateFmi());
                }
            });
        }
    }
}
