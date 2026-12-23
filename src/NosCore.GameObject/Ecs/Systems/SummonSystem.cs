//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

public static class SummonSystem
{
    private static readonly QueryDescription SummonsQuery = new QueryDescription()
        .WithAll<SummonerComponent, HealthComponent>().WithNone<SunWolfOrderComponent>();

    // The summons already dead, to take off the map, and the living ones whose time is up or whose
    // summoner has fallen or left, to disappear.
    public static (List<Entity> Dead, List<Entity> Leaving) TakeDue(MapWorld world, Instant now)
    {
        var dead = new List<Entity>();
        var leaving = new List<Entity>();
        world.Exclusive(w => w.Query(in SummonsQuery, (Entity entity, ref SummonerComponent summon, ref HealthComponent health) =>
        {
            if (!health.IsAlive)
            {
                dead.Add(entity);
            }
            else if (summon.DisappearsAt <= now || !w.IsAlive(summon.Summoner)
                || !w.Has<HealthComponent>(summon.Summoner) || !w.Get<HealthComponent>(summon.Summoner).IsAlive)
            {
                leaving.Add(entity);
            }
        }));
        return (dead, leaving);
    }
}
