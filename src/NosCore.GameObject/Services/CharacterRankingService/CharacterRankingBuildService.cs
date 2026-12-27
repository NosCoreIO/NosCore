//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Core.Time;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.FactionWarService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

// Runs on the master, so every channel shows the same lists. The client tells the player the lists change once
// a day at 5 AM.
public class CharacterRankingBuildService(IDao<CharacterRankingDto, long> rankingDao, IRankedPlacesService rankedPlaces,
        IDaoTransactionScope daoTransactionScope, IClock clock)
    : ICharacterRankingBuildService
{
    // The ranking before the new one stays: a channel can be reading it right now.
    private const int OlderKept = 1;

    private static readonly LocalTime RefreshTime = new(5, 0);

    public async Task BuildIfDueAsync()
    {
        var now = clock.GetCurrentInstant();
        var due = ServerCalendar.Local.Last(RefreshTime, now);
        if (await rankingDao.Where(r => !r.ClosesMonth && r.BuiltAt >= due).AnyAsync())
        {
            return;
        }

        var places = await rankedPlaces.RankAsync(
            c => c.CountsThisMonth(now) ? c.Compliment : 0,
            c => c.CountsThisMonth(now) ? c.MonthlyReputation : 0,
            c => c.IsCurrent(now) ? c.MonthlyAct4Points : 0);
        await using var transaction = daoTransactionScope.Begin();
        if (await rankedPlaces.StoreAsync(new CharacterRankingDto { BuiltAt = now }, places, OlderKept))
        {
            await transaction.CommitAsync();
        }
    }
}
