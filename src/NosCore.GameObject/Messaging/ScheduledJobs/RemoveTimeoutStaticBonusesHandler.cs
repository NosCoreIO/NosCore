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
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RemoveTimeoutStaticBonusesHandler(IExpiredBonusService expiredBonusService,
        IClock clock,
        ISessionRegistry sessionRegistry)
    {
        public static readonly Duration Period = Duration.FromMinutes(1);

        [UsedImplicitly]
        public Task Handle(RemoveTimeoutStaticBonusesMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                await session.SendPacketsAsync(session.Character.GenerateLastHoursWarnings(now, Period));
                await expiredBonusService.RemoveExpiredAsync(session.Character);
            });
        }
    }
}
