//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

// Before the monsters act, so a summon whose time is up does not strike once more.
[MapTick(100)]
public sealed class SummonTick(ISummonService summons) : IMapTick
{
    public Task TickAsync(MapInstance map, Instant now) => summons.TickAsync(map);
}
