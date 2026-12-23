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

[MapTick(112)]
public sealed class WearAwayTick(IWearAwayService wearAway) : IMapTick
{
    public Task TickAsync(MapInstance map, Instant now) => wearAway.TickAsync(map, now);
}
