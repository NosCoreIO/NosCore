//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(170)]
public sealed class MateRevivalTick(IMateRevivalService revival) : IMapTick
{
    public Task TickAsync(MapInstance map, Instant now) => revival.TickAsync(map);
}
