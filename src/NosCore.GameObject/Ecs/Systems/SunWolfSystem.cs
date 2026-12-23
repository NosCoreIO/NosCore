//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

public static class SunWolfSystem
{
    private static readonly QueryDescription OwnersQuery = new QueryDescription().WithAll<SunWolfOwnerComponent>();

    private static readonly QueryDescription WolvesQuery = new QueryDescription().WithAll<SunWolfOrderComponent, SummonerComponent>();

    public static List<Entity> Owners(MapWorld world)
    {
        var owners = new List<Entity>();
        world.Exclusive(w => w.Query(in OwnersQuery, (Entity entity, ref SunWolfOwnerComponent owner) =>
        {
            if (owner.SunWolfVNum != 0)
            {
                owners.Add(entity);
            }
        }));
        return owners;
    }

    public static List<Entity> Abandoned(MapWorld world)
    {
        var abandoned = new List<Entity>();
        world.Exclusive(w => w.Query(in WolvesQuery, (Entity entity, ref SummonerComponent summon) =>
        {
            if (!w.IsAlive(summon.Summoner))
            {
                abandoned.Add(entity);
            }
        }));
        return abandoned;
    }
}
