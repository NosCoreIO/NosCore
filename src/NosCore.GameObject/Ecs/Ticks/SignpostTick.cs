//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(30, WhileAsleep = true)]
public sealed class SignpostTick : IMapTick
{
    private readonly SignpostSystem _system = new();
    private readonly List<Entity> _expired = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _expired.Clear();
        _system.TakeExpired(map.EcsWorld, now, _expired);
        foreach (var entity in _expired)
        {
            await new NpcComponentBundle(entity, map.EcsWorld).TakeDownAsync();
        }
    }
}
