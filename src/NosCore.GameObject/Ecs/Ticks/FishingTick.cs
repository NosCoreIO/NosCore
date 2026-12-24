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
using NosCore.GameObject.Services.FishingService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

// Before the buffs, so a line whose time is up is taken in here rather than by its card running out.
[MapTick(135)]
public sealed class FishingTick(IFishingService fishing) : IMapTick
{
    private readonly QueryDescription _players = new QueryDescription().WithAll<PlayerComponent, FishingComponent>();
    private readonly List<Entity> _anglers = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _anglers.Clear();
        map.EcsWorld.Exclusive(w => w.Query(in _players, (Entity entity, ref FishingComponent state) =>
        {
            if (state.CastLine != null)
            {
                _anglers.Add(entity);
            }
        }));

        foreach (var entity in _anglers)
        {
            if (!map.EcsWorld.IsAlive(entity))
            {
                continue;
            }

            try
            {
                await fishing.TickAsync(new PlayerComponentBundle(entity, map.EcsWorld), now);
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "angler", map.EcsWorld.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }
}
