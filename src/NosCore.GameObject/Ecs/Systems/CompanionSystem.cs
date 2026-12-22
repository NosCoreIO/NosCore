//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

public static class CompanionSystem
{
    private static readonly QueryDescription CompanionsQuery = new QueryDescription()
        .WithAll<CompanionComponent, HealthComponent>();

    public static Entity? LivingCompanionOf(MapWorld world, long characterId) => world.Exclusive(w =>
    {
        Entity? found = null;
        w.Query(in CompanionsQuery, (Entity entity, ref CompanionComponent companion, ref HealthComponent health) =>
        {
            if (companion.CharacterId == characterId && health.IsAlive)
            {
                found = entity;
            }
        });
        return found;
    });
}
