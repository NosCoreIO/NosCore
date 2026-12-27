//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class ResetGlacernonSeasonHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public Task Handle(ResetGlacernonSeasonMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(session => session.Character.StartSeasonIfDueAsync(now));
        }
    }
}
