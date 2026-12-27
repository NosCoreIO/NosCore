//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Core.Time;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MailService;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

// Runs on the master, so every channel shows the same lists. They hold the active player characters of each
// server; staff and closed or banned accounts are left out. The client tells the player the lists change once
// a day at 5 AM.
public class CharacterRankingBuildService(IDao<CharacterRankingDto, long> rankingDao, IDao<CharacterRankingPlaceDto, long> placeDao,
        IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao, IDaoTransactionScope daoTransactionScope,
        IMailService mailService, IClock clock, ILogger<CharacterRankingBuildService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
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
        var previous = await rankingDao.Where(r => true).OrderByDescending(r => r.CharacterRankingId).FirstOrDefaultAsync();
        if (previous?.BuiltAt >= due)
        {
            return;
        }

        var unranked = await accountDao.Where(a => a.Authority != AuthorityType.User).Select(a => a.AccountId).ToListAsync();
        var characters = await characterDao.Where(c => c.State == CharacterState.Active && !unranked.Contains(c.AccountId)).ToListAsync();
        var places = Rank(characters, now);
        List<long> prizes;
        await using (var transaction = daoTransactionScope.Begin())
        {
            var ranking = await rankingDao.TryInsertOrUpdateAsync(new CharacterRankingDto { BuiltAt = now }).OrThrowAsync();
            foreach (var place in places)
            {
                place.CharacterRankingId = ranking.CharacterRankingId;
            }

            await placeDao.TryInsertOrUpdateAsync(places).OrThrowAsync();
            await DeleteOldAsync(ranking.CharacterRankingId);
            prizes = await StorePrizesAsync(previous, characters, now);
            await transaction.CommitAsync();
        }

        foreach (var mailId in prizes)
        {
            Exception? failure = null;
            try
            {
                if (await mailService.ShowStoredMailAsync(mailId))
                {
                    continue;
                }
            }
            catch (Exception ex)
            {
                failure = ex;
                NosCoreMetrics.RecordFailure(FailureBoundary.Broadcast);
            }

            logger.LogWarning(failure, logLanguage[LogLanguageKey.RANKING_PRIZE_NOT_SHOWN], mailId);
        }
    }

    // Saving the prizes with the new list makes a restart safe even when the channels already reset the scores.
    private async Task<List<long>> StorePrizesAsync(CharacterRankingDto? previous, List<CharacterDto> characters, Instant now)
    {
        var month = RankingMonth.StartOf(now);
        if (previous == null || previous.BuiltAt >= month || previous.BuiltAt < RankingMonth.StartOf(month - Duration.Epsilon))
        {
            return [];
        }

        var eligible = characters.Select(c => c.CharacterId).ToHashSet();
        var last = await placeDao.Where(p => p.CharacterRankingId == previous.CharacterRankingId).ToListAsync();
        var prizes = new List<long>();
        foreach (var place in last)
        {
            if (eligible.Contains(place.CharacterId) && Prize(place) is { } box)
            {
                prizes.Add(await mailService.StorePrizeAsync(place.CharacterId, box));
            }
        }

        return prizes;
    }

    private static short? Prize(CharacterRankingPlaceDto place) => place.RankingType switch
    {
        CharacterRankingType.Popularity when place.Place <= 3 => 5993,
        CharacterRankingType.Reputation when place.Place <= 100 => 5994,
        CharacterRankingType.CombatPoints when place.Place <= 10 => 5995,
        _ => null
    };

    // The ranking before the new one stays: a channel can be reading it right now.
    private async Task DeleteOldAsync(long newest)
    {
        var old = await rankingDao.Where(r => r.CharacterRankingId < newest)
            .OrderByDescending(r => r.CharacterRankingId).Skip(1).Select(r => r.CharacterRankingId).ToListAsync();
        if (old.Count == 0)
        {
            return;
        }

        var places = await placeDao.Where(p => old.Contains(p.CharacterRankingId)).Select(p => p.CharacterRankingPlaceId).ToListAsync();
        await placeDao.TryDeleteAsync(places).OrThrowAsync();
        await rankingDao.TryDeleteAsync(old).OrThrowAsync();
    }

    private static List<CharacterRankingPlaceDto> Rank(List<CharacterDto> characters, Instant now)
    {
        return characters.GroupBy(c => c.ServerId).SelectMany(server =>
        {
            var earnedThisMonth = server.Where(c => c.CountsThisMonth(now)).ToList();
            return Top(earnedThisMonth, CharacterRankingType.Popularity, c => c.Compliment, PopularityPlaces)
                .Concat(Top(earnedThisMonth, CharacterRankingType.Reputation, c => c.MonthlyReputation, ReputationPlaces))
                .Concat(Top(server.Where(c => c.IsCurrent(now)), CharacterRankingType.CombatPoints, c => c.Act4Points, CombatPointsPlaces));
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
