//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

public class RankedPlacesService(IDao<CharacterRankingDto, long> rankingDao, IDao<CharacterRankingPlaceDto, long> placeDao,
        IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao)
    : IRankedPlacesService
{
    public const int PopularityPlaces = 30;
    public const int ReputationPlaces = 100;
    public const int CombatPointsPlaces = 30;

    public async Task<List<CharacterRankingPlaceDto>> RankAsync(Func<CharacterDto, long> popularity,
        Func<CharacterDto, long> reputation, Func<CharacterDto, long> combatPoints)
    {
        var unranked = await accountDao.Where(a => a.Authority != AuthorityType.User).Select(a => a.AccountId).ToListAsync();
        var characters = await characterDao.Where(c => c.State == CharacterState.Active && !unranked.Contains(c.AccountId)).ToListAsync();
        return characters.GroupBy(c => c.ServerId).SelectMany(server =>
            Top(server, CharacterRankingType.Popularity, popularity, PopularityPlaces)
                .Concat(Top(server, CharacterRankingType.Reputation, reputation, ReputationPlaces))
                .Concat(Top(server, CharacterRankingType.CombatPoints, combatPoints, CombatPointsPlaces))).ToList();
    }

    public async Task<bool> StoreAsync(CharacterRankingDto ranking, List<CharacterRankingPlaceDto> places, int olderKept)
    {
        if (await rankingDao.TryInsertOrUpdateAsync(ranking) is not { } stored)
        {
            return false;
        }

        foreach (var place in places)
        {
            place.CharacterRankingId = stored.CharacterRankingId;
        }

        return await placeDao.TryInsertOrUpdateAsync(places) && await DeleteOldAsync(stored, olderKept);
    }

    private async Task<bool> DeleteOldAsync(CharacterRankingDto newest, int olderKept)
    {
        var old = await rankingDao.Where(r => r.ClosesMonth == newest.ClosesMonth && r.CharacterRankingId < newest.CharacterRankingId)
            .OrderByDescending(r => r.CharacterRankingId).Skip(olderKept).Select(r => r.CharacterRankingId).ToListAsync();
        if (old.Count == 0)
        {
            return true;
        }

        var places = await placeDao.Where(p => old.Contains(p.CharacterRankingId)).Select(p => p.CharacterRankingPlaceId).ToListAsync();
        return await placeDao.TryDeleteAsync(places) != null && await rankingDao.TryDeleteAsync(old) != null;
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
