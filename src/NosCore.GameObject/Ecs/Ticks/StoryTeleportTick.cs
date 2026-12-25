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
using NosCore.GameObject.Services.QuestService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(185)]
public sealed class StoryTeleportTick(IStoryTeleportService storyTeleports) : IMapTick
{
    private readonly QueryDescription _players = new QueryDescription().WithAll<PlayerComponent, PlayerStateComponent>();
    private readonly List<Entity> _waiting = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _waiting.Clear();
        map.EcsWorld.Exclusive(w => w.Query(in _players, (Entity entity, ref PlayerStateComponent state) =>
        {
            if (state is { DelayedScriptTeleport: not null, IsChangingMapInstance: false })
            {
                _waiting.Add(entity);
            }
        }));

        foreach (var entity in _waiting)
        {
            if (!map.EcsWorld.IsAlive(entity))
            {
                continue;
            }

            try
            {
                await storyTeleports.OfferDelayedAsync(new PlayerComponentBundle(entity, map.EcsWorld));
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "story teleport", map.EcsWorld.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }
}
