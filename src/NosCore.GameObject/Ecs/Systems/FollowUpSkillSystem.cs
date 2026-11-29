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

public class FollowUpSkillSystem
{
    private readonly QueryDescription _query = new QueryDescription().WithAll<FollowUpSkillComponent>();

    // Takes back every follow-up skill whose chance has run out, so each is withdrawn once.
    public void TakeExpired(MapWorld world, Instant now, List<Entity> expired)
    {
        world.Exclusive(w => w.Query(in _query, (Entity entity, ref FollowUpSkillComponent followUp) =>
        {
            if (followUp.FollowUpSkillVnum == 0 || followUp.FollowUpExpiresAt > now)
            {
                return;
            }

            followUp = default;
            expired.Add(entity);
        }));
    }
}
