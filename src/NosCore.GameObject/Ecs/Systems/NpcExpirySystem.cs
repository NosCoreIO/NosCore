//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

public class NpcExpirySystem
{
    private static readonly Duration DeathAnimation = Duration.FromMilliseconds(600);
    private readonly QueryDescription _expiringQuery = new QueryDescription()
        .WithAll<NpcStateComponent, ExpiryComponent, HealthComponent>();

    public void TakeExpired(MapWorld world, Instant now, List<Entity> expired, List<Entity> toRemove)
    {
        world.Exclusive(w => w.Query(in _expiringQuery, (Entity entity, ref ExpiryComponent expiry, ref HealthComponent health) =>
        {
            var left = expiry.ExpiresAt - now;
            if (left > Duration.Zero)
            {
                if (health.IsAlive)
                {
                    health.Hp = Math.Min(health.MaxHp, (int)Math.Ceiling(left / ExpiryComponent.TimePerHp));
                }
                return;
            }

            if (health.IsAlive)
            {
                health.Hp = 0;
                health.IsAlive = false;
                expiry.DiedAt = now;
                expired.Add(entity);
            }
            else if (now >= (expiry.DiedAt ?? expiry.ExpiresAt) + DeathAnimation)
            {
                toRemove.Add(entity);
            }
        }));
    }
}
