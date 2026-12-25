//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

// The Messenger's three ranking tabs. They hold the active player characters of this world
// server; staff and closed or banned accounts are left out. The client tells the player the
// lists change once a day at 5 AM, so they are built then and kept in between.
public class CharacterRankingService(IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao,
        IOptions<WorldConfiguration> worldConfiguration, IClock clock)
    : ICharacterRankingService, ISingletonService
{
    public const int PopularityPlaces = 30;
    public const int ReputationPlaces = 100;
    public const int CombatPointsPlaces = 30;

    private static readonly LocalTime RefreshTime = new(5, 0);

    private Built? _built;

    private Built? _shown;

    public async Task<CharacterRankings> GetRankingsAsync() => (await CurrentAsync()).Rankings;

    public async Task<CharacterRankings?> GetRenewedRankingsAsync()
    {
        var built = await CurrentAsync();
        if (ReferenceEquals(built, _shown))
        {
            return null;
        }

        _shown = built;
        return built.Rankings;
    }

    // Read from the last build: entering the world refreshes it before any icon is drawn.
    public int? GetReputationPlace(long characterId) =>
        _built?.ReputationPlaces.TryGetValue(characterId, out var place) == true ? place : null;

    private async Task<Built> CurrentAsync()
    {
        var now = clock.GetCurrentInstant();
        var built = _built;
        if (built == null || built.At < ServerCalendar.Local.Last(RefreshTime, now))
        {
            _built = built = await BuildAsync(now);
        }

        return built;
    }

    private async Task<Built> BuildAsync(Instant now)
    {
        var unranked = await accountDao.Where(a => a.Authority != AuthorityType.User).Select(a => a.AccountId).ToListAsync();
        var serverId = worldConfiguration.Value.ServerId;
        var characters = await characterDao.Where(c => c.ServerId == serverId && c.State == CharacterState.Active
                && !unranked.Contains(c.AccountId)).ToListAsync();
        var earnedThisMonth = characters.Where(c => c.CountsThisMonth(now)).ToList();
        var rankings = new CharacterRankings(
            Top(earnedThisMonth, c => c.Compliment, PopularityPlaces),
            Top(earnedThisMonth, c => c.MonthlyReputation, ReputationPlaces),
            Top(characters.Where(c => c.IsCurrent(now)), c => c.Act4Points, CombatPointsPlaces));
        var places = Top(earnedThisMonth, c => c.MonthlyReputation, int.MaxValue)
            .Select((c, index) => (c.CharacterId, Place: index + 1))
            .ToDictionary(c => c.CharacterId, c => c.Place);
        return new Built(rankings, places, now);
    }

    // A character with nothing to show is not ranked: on a young server the lists would
    // otherwise be every character in the order they were created.
    private static IReadOnlyList<RankedCharacter> Top(IEnumerable<CharacterDto> characters,
        Func<CharacterDto, long> score, int places) =>
        characters.Select(c => (Character: c, Score: score(c)))
            .Where(c => c.Score > 0)
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Character.Name, StringComparer.Ordinal)
            .Take(places)
            .Select(c => new RankedCharacter(c.Character.CharacterId, c.Character.Level, c.Character.HeroLevel,
                c.Score, c.Character.Name))
            .ToList();

    private sealed record Built(CharacterRankings Rankings, IReadOnlyDictionary<long, int> ReputationPlaces, Instant At);
}
