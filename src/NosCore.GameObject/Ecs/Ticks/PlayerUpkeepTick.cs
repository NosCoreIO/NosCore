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
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Ecs.Ticks;

// After the buffs have run out, so a card that is still due starts over on the same tick. The maximum HP and MP
// come last: gear, buffs, passives and family bonuses all move them.
[MapTick(145)]
public sealed class PlayerUpkeepTick(IStandingCardService standingCards, IVitalityService vitality) : IMapTick
{
    private readonly QueryDescription _players = new QueryDescription().WithAll<PlayerComponent, PlayerStateComponent>();
    private readonly List<Entity> _settled = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _settled.Clear();
        map.EcsWorld.Exclusive(w => w.Query(in _players, (Entity entity, ref PlayerStateComponent state) =>
        {
            if (!state.IsChangingMapInstance)
            {
                _settled.Add(entity);
            }
        }));

        foreach (var entity in _settled)
        {
            // A player can leave while the ones before are refreshed.
            if (!map.EcsWorld.IsAlive(entity))
            {
                continue;
            }

            try
            {
                var character = new PlayerComponentBundle(entity, map.EcsWorld);
                await standingCards.RefreshAsync(character);
                await vitality.RefreshAndNotifyAsync(character);
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, "player upkeep", map.EcsWorld.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }
}
