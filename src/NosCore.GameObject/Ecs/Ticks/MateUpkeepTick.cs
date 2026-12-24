//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Ecs.Ticks;

// Right after the players', and for the same reason: the cards that raise a maximum come and go with the buffs.
[MapTick(146)]
public sealed class MateUpkeepTick(IMateVitalityService vitality) : IMapTick
{
    private readonly QueryDescription _mates = new QueryDescription().WithAll<MateStateComponent, BuffStateComponent>();
    private readonly List<Entity> _out = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _out.Clear();
        map.EcsWorld.Exclusive(w => w.Query(in _mates, (Entity entity) => _out.Add(entity)));

        foreach (var entity in _out)
        {
            if (!map.EcsWorld.IsAlive(entity))
            {
                continue;
            }

            try
            {
                await vitality.RefreshAsync(new MateComponentBundle(entity, map.EcsWorld));
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "mate upkeep", map.EcsWorld.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }
}
