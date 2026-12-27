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
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

// Runs on the master, so every channel shows the same lists. They hold the active player characters of each
// server; staff and closed or banned accounts are left out. The client tells the player the lists change once
// a day at 5 AM.
public class CharacterRankingBuildService(IDao<CharacterRankingDto, long> rankingDao, IDao<CharacterRankingPlaceDto, long> placeDao,
        IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao, IDaoTransactionScope daoTransactionScope, IClock clock)
    : ICharacterRankingBuildService
{
    public const int PopularityPlaces = 30;
    public const int ReputationPlaces = 100;
    public const int CombatPointsPlaces = 30;

    private static readonly LocalTime RefreshTime = new(5, 0);

    public async Task BuildIfDueAsync()
    {
        var now = clock.GetCurrentInstant();
        var due = ServerCalendar.Local.Last(RefreshTime, now);
        if (await rankingDao.Where(r => r.BuiltAt >= due).AnyAsync())
        {
            return;
        }

        var places = await RankAsync(now);
        await using var transaction = daoTransactionScope.Begin();
        if (await rankingDao.TryInsertOrUpdateAsync(new CharacterRankingDto { BuiltAt = now }) is not { } ranking)
        {
            return;
        }

        foreach (var place in places)
        {
            place.CharacterRankingId = ranking.CharacterRankingId;
        }

        if (await placeDao.TryInsertOrUpdateAsync(places) && await DeleteOldAsync(ranking.CharacterRankingId))
        {
            await transaction.CommitAsync();
        }
    }

    // The ranking before the new one stays: a channel can be reading it right now.
    private async Task<bool> DeleteOldAsync(long newest)
    {
        var old = await rankingDao.Where(r => r.CharacterRankingId < newest)
            .OrderByDescending(r => r.CharacterRankingId).Skip(1).Select(r => r.CharacterRankingId).ToListAsync();
        if (old.Count == 0)
        {
            return true;
        }

        var places = await placeDao.Where(p => old.Contains(p.CharacterRankingId)).Select(p => p.CharacterRankingPlaceId).ToListAsync();
        return await placeDao.TryDeleteAsync(places) != null && await rankingDao.TryDeleteAsync(old) != null;
    }

    private async Task<List<CharacterRankingPlaceDto>> RankAsync(Instant now)
    {
        var unranked = await accountDao.Where(a => a.Authority != AuthorityType.User).Select(a => a.AccountId).ToListAsync();
        var characters = await characterDao.Where(c => c.State == CharacterState.Active && !unranked.Contains(c.AccountId)).ToListAsync();
        return characters.GroupBy(c => c.ServerId).SelectMany(server =>
        {
            var earnedThisMonth = server.Where(c => c.CountsThisMonth(now)).ToList();
            return Top(earnedThisMonth, CharacterRankingType.Popularity, c => c.Compliment, PopularityPlaces)
                .Concat(Top(earnedThisMonth, CharacterRankingType.Reputation, c => c.MonthlyReputation, ReputationPlaces))
                .Concat(Top(server.Where(c => c.IsCurrent(now)), CharacterRankingType.CombatPoints, c => c.MonthlyAct4Points, CombatPointsPlaces));
        }).ToList();
    }

    // A character with nothing to show is not ranked: on a young server the lists would
    // otherwise be every character in the order they were created.
    private static IEnumerable<CharacterRankingPlaceDto> Top(IEnumerable<CharacterDto> characters, CharacterRankingType type,
        Func<CharacterDto, long> score, int places) =>
        characters.Select(c => (Character: c, Score: score(c)))
            .Where(c => c.Score > 0)
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Character.Name, StringComparer.Ordinal)
            .Take(places)
            .Select((c, index) => new CharacterRankingPlaceDto
            {
                ServerId = c.Character.ServerId,
                RankingType = type,
                Place = (short)(index + 1),
                CharacterId = c.Character.CharacterId,
                Name = c.Character.Name,
                Level = c.Character.Level,
                HeroLevel = c.Character.HeroLevel,
                Score = c.Score
            });
}
