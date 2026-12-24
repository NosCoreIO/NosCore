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
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(150)]
public sealed class RegenerationTick(IRegenerationService regeneration) : IMapTick
{
    private readonly RegenerationSystem _system = new();
    private readonly List<Entity> _due = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _system.RegenerateNpcs(map.EcsWorld, now);
        _system.RegenerateMonsters(map.EcsWorld, now);
        _due.Clear();
        _system.FindDue(map.EcsWorld, now, _due);
        foreach (var entity in _due)
        {
            try
            {
                await regeneration.RegenerateAsync(new PlayerComponentBundle(entity, map.EcsWorld));
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "regeneration", map.EcsWorld.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }
}
