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
using NosCore.Core.Time;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SpecialistCardService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RefillSpecialistPointsHandler(IClock clock, ISessionRegistry sessionRegistry,
        IOptions<WorldConfiguration> worldConfiguration)
    {
        [UsedImplicitly]
        public Task Handle(RefillSpecialistPointsMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                var character = session.Character;
                if (!ServerCalendar.Local.IsSameDay(character.SpPointsRefilledAt, now))
                {
                    await session.SendPacketsAsync(character.GenerateReopenedDailyQuests(now));
                }

                if (character.RefillSpPointsIfDue(now, worldConfiguration))
                {
                    await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
                }
            });
        }
    }
}
