//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.CharacterRankingService;

// The Messenger's three ranking tabs as the master last built them, for this server's characters.
public class CharacterRankingService(IDao<CharacterRankingDto, long> rankingDao, IDao<CharacterRankingPlaceDto, long> placeDao,
        IOptions<WorldConfiguration> worldConfiguration)
    : ICharacterRankingService, ISingletonService
{
    private static readonly Shown Nothing = new(null, new CharacterRankings([], [], []), new Dictionary<long, int>());

    private Shown _shown = Nothing;

    private long? _handedOut;

    public async Task<CharacterRankings> GetRankingsAsync() =>
        (_shown.Id == null ? await RefreshAsync() : _shown).Rankings;

    public async Task<CharacterRankings?> GetRenewedRankingsAsync()
    {
        var shown = await RefreshAsync();
        if (shown.Id == _handedOut)
        {
            return null;
        }

        _handedOut = shown.Id;
        return shown.Rankings;
    }

    // Read from the lists in memory: entering the world loads them before any icon is drawn.
    public int? GetReputationPlace(long characterId) =>
        _shown.ReputationPlaces.TryGetValue(characterId, out var place) ? place : null;

    private Task<Shown> RefreshAsync() => MapExecutor.StepAwayAsync(ReadAsync);

    private async Task<Shown> ReadAsync()
    {
        var newest = await rankingDao.Where(r => !r.ClosesMonth).OrderByDescending(r => r.CharacterRankingId)
            .Select(r => (long?)r.CharacterRankingId).FirstOrDefaultAsync();
        if (newest == _shown.Id)
        {
            return _shown;
        }

        var serverId = worldConfiguration.Value.ServerId;
        var places = await placeDao.Where(p => p.CharacterRankingId == newest && p.ServerId == serverId)
            .OrderBy(p => p.Place).ToListAsync();
        var byType = places.ToLookup(p => p.RankingType);
        return _shown = new Shown(newest,
            new CharacterRankings(Listed(byType[CharacterRankingType.Popularity]), Listed(byType[CharacterRankingType.Reputation]),
                Listed(byType[CharacterRankingType.CombatPoints])),
            byType[CharacterRankingType.Reputation].ToDictionary(p => p.CharacterId, p => (int)p.Place));
    }

    private static IReadOnlyList<RankedCharacter> Listed(IEnumerable<CharacterRankingPlaceDto> places) =>
        places.Select(p => new RankedCharacter(p.CharacterId, p.Level, p.HeroLevel, p.Score, p.Name)).ToList();

    private sealed record Shown(long? Id, CharacterRankings Rankings, IReadOnlyDictionary<long, int> ReputationPlaces);
}
