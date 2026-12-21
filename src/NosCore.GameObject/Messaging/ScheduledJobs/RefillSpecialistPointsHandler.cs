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
        public Task Handle(RefillSpecialistPointsMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(session =>
                session.Character.RefillSpPointsIfDue(now, worldConfiguration)
                    ? session.SendPacketAsync(session.Character.GenerateSpPoint(worldConfiguration))
                    : Task.CompletedTask);
        }
    }
}
