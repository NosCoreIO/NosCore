//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterRankingService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class ShowRenewedRankingsHandler(ICharacterRankingService characterRankingService, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(ShowRenewedRankingsMessage _)
        {
            if (await characterRankingService.GetRenewedRankingsAsync() is not { } rankings)
            {
                return;
            }

            var lists = rankings.GenerateLists();
            await sessionRegistry.ForEachPlayerAsync(session => session.SendPacketsAsync(lists));
        }
    }
}
