//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpecialistGaugeService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(130)]
public sealed class SpecialistGaugeTick(ISpecialistGaugeService specialistGauges) : IMapTick
{
    private readonly QueryDescription _gauges = new QueryDescription().WithAll<PlayerComponent, PlayerStateComponent, SpecialistGaugeComponent>();
    private readonly List<Entity> _filled = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _filled.Clear();
        map.EcsWorld.Exclusive(w => w.Query(in _gauges, (Entity entity, ref PlayerStateComponent state, ref SpecialistGaugeComponent gauge) =>
        {
            if (gauge.GaugePoints > 0 && !state.IsChangingMapInstance)
            {
                _filled.Add(entity);
            }
        }));

        foreach (var entity in _filled)
        {
            await specialistGauges.DrainAsync(new PlayerComponentBundle(entity, map.EcsWorld), now);
        }
    }
}
