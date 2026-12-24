//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.FishingService;

public sealed class FishingCatalog(List<FishDto> fish, List<FishingGroundDto> grounds, List<FishingSpotDto> spots, List<FishingCatchDto> catches)
    : IFishingCatalog, ISingletonService
{
    private readonly FrozenDictionary<short, FishDto> _fish = fish.ToFrozenDictionary(f => f.ItemVNum);
    private readonly FrozenDictionary<short, FishingGroundDto> _grounds = grounds.ToFrozenDictionary(g => g.FishingGroundId);
    private readonly FrozenDictionary<(short, short, short), short> _spots =
        spots.ToFrozenDictionary(s => (s.MapId, s.MapX, s.MapY), s => s.FishingGroundId);
    private readonly ILookup<short, FishingCatchDto> _extras = catches.Where(c => c.IsExtra).ToLookup(c => c.FishingGroundId);
    private readonly ILookup<short, (FishDto, int)> _fishByGround = catches.Where(c => !c.IsExtra)
        .Join(fish, c => c.ItemVNum, f => f.ItemVNum, (c, f) => (c.FishingGroundId, Row: (f, c.Chance)))
        .ToLookup(row => row.FishingGroundId, row => row.Row);

    public IReadOnlyCollection<FishingGroundDto> Grounds => _grounds.Values;

    public FishingGroundDto? FindGround(short mapId, short x, short y) =>
        _spots.TryGetValue((mapId, x, y), out var ground) ? _grounds.GetValueOrDefault(ground) : null;

    public FishDto? GetFish(short itemVNum) => _fish.GetValueOrDefault(itemVNum);

    public IReadOnlyList<(FishDto Fish, int Chance)> FishOf(short groundId) => [.. _fishByGround[groundId]];

    public IReadOnlyList<FishingCatchDto> ExtrasOf(short groundId) => [.. _extras[groundId]];
}
