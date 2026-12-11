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

[MapTick(110)]
public sealed class MonsterModeTick(IMonsterModeService modes) : IMapTick
{
    public Task TickAsync(MapInstance map, Instant now) => modes.TickAsync(map);
}
