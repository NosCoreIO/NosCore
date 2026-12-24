//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.LandOfLifeService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class TickLandOfLifeHandler(ISessionRegistry sessionRegistry, ILandOfLifeService landOfLifeService)
    {
        [UsedImplicitly]
        public Task Handle(TickLandOfLifeMessage _)
        {
            landOfLifeService.RefreshExperienceRate();
            return sessionRegistry.ForEachPlayerAsync(landOfLifeService.SpendMinuteAsync);
        }
    }
}
