//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.DigestionService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(160)]
public sealed class DigestionTick(IDigestionService digestion) : IMapTick
{
    public Task TickAsync(MapInstance map, Instant now) => digestion.TickAsync(map);
}
