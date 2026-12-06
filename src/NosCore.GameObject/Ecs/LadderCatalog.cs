//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Ecs;

public sealed class LadderCatalog : ISingletonService
{
    private readonly ReputationBand[] _reputation;
    private readonly DignityBand[] _dignity;
    private readonly ICharacterRankingService? _rankings;

    public LadderCatalog(List<ReputationLevelDto> reputationLevels, List<DignityLevelDto> dignityLevels,
        ICharacterRankingService? rankings = null)
    {
        _rankings = rankings;
        _reputation = reputationLevels
            .OrderByDescending(level => level.MinReputation)
            .Select(level => new ReputationBand(level.MinReputation, (ReputationType)level.ReputationLevelId))
            .ToArray();

        MaxDignity = dignityLevels.FirstOrDefault(level => level.DignityLevelId == (byte)DignityType.Default)?.MaxDignity;

        // Worst first, so the first band a value falls into is the one it belongs to.
        _dignity = dignityLevels
            .SelectMany(level => level.MaxDignity is { } max ? new[] { new DignityBand(max, (DignityType)level.DignityLevelId) } : [])
            .OrderBy(band => band.MaxDignity)
            .ToArray();
    }

    public short? MaxDignity { get; }

    public ReputationType FromReputation(long reputation)
    {
        foreach (var band in _reputation)
        {
            if (reputation >= band.MinReputation)
            {
                return band.Tier;
            }
        }

        // Reputation can go negative, below the floor of the lowest band the client declares.
        return ReputationType.GreenBeginner;
    }

    // Past the highest band, the icon is the character's place in the reputation ranking rather than
    // an amount: places 14 to 43 and 4 to 13 draw the two Legend icons, and the first three the heroes.
    public ReputationType FromReputation(long characterId, long reputation)
    {
        var tier = FromReputation(reputation);
        if (_rankings == null || _reputation.Length == 0 || tier != _reputation[0].Tier)
        {
            return tier;
        }

        var ranking = _rankings.GetRankings().Reputation;
        for (var i = 0; i < ranking.Count; i++)
        {
            if (ranking[i].CharacterId == characterId)
            {
                return (i + 1) switch
                {
                    1 => ReputationType.LegendaryHero,
                    2 => ReputationType.MysteriousHero,
                    3 => ReputationType.AncientHero,
                    <= 13 => ReputationType.BlueLegend,
                    <= CharacterRankingService.ReputationPlaces => ReputationType.GreenLegend,
                    _ => tier,
                };
            }
        }

        return tier;
    }

    public DignityType FromDignity(short dignity)
    {
        foreach (var band in _dignity)
        {
            if (dignity <= band.MaxDignity)
            {
                return band.Tier;
            }
        }

        return DignityType.Default;
    }

    private readonly record struct ReputationBand(long MinReputation, ReputationType Tier);

    private readonly record struct DignityBand(short MaxDignity, DignityType Tier);
}
