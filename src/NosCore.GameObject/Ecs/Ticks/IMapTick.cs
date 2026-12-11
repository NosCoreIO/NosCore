//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

// One step of a map's 400 ms life loop. Mark the class with [MapTick] and NosCore.EcsGenerator
// builds it for every map, in order, with its constructor arguments taken from the container.
public interface IMapTick
{
    Task TickAsync(MapInstance map, Instant now);
}
