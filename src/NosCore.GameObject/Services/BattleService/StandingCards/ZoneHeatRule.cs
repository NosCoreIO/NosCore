//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

public sealed class ZoneHeatRule(ICardCatalog cards, List<MapTypeDto> mapTypes, List<MapTypeMapDto> mapTypeMaps) : IStandingCardRule
{
    private readonly Dictionary<short, short> _zoneCardByMap = mapTypeMaps
        .Join(mapTypes.Where(t => t.ZoneCardId.HasValue), m => m.MapTypeId, t => t.MapTypeId,
            (m, t) => (m.MapId, CardId: t.ZoneCardId.GetValueOrDefault()))
        .GroupBy(m => m.MapId)
        .ToDictionary(g => g.Key, g => g.First().CardId);

    private readonly HashSet<short> _zoneCards = mapTypes
        .Where(t => t.ZoneCardId.HasValue).Select(t => t.ZoneCardId.GetValueOrDefault()).ToHashSet();

    public bool Owns(short cardId) => _zoneCards.Contains(cardId);

    public IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held) =>
        _zoneCardByMap.TryGetValue(character.MapInstance.Map.MapId, out var zoneCard)
        && !held.Any(id => cards.IsGrantedBy(id, ItemEffectType.HeatResistance))
            ? [zoneCard]
            : [];
}
