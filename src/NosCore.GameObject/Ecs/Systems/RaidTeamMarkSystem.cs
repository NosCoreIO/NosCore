//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.GroupService;

namespace NosCore.GameObject.Ecs.Systems;

public readonly record struct RaidTeamMark(long CharacterId, Group Team, bool Leads);

// The mark over whoever is in a raid team. Once the raid has started only its leader keeps one.
public class RaidTeamMarkSystem
{
    private static readonly Duration MarkDelay = Duration.FromSeconds(5);

    private readonly QueryDescription _query = new QueryDescription()
        .WithAll<EntityIdentityComponent, PlayerContextComponent, RaidTeamMarkComponent>();

    public void TakeDue(MapWorld world, Instant now, List<RaidTeamMark> due)
    {
        world.Exclusive(w => w.Query(in _query, (Entity entity, ref EntityIdentityComponent identity, ref PlayerContextComponent context,
            ref RaidTeamMarkComponent mark) =>
        {
            if (context.Group is not { Raid: not null } team || now - mark.RaidTeamMarkPlayed < MarkDelay)
            {
                return;
            }

            var leads = team.LeaderId == identity.VisualId;
            if (!leads && team.RaidRun != null)
            {
                return;
            }

            mark = new RaidTeamMarkComponent(now);
            due.Add(new RaidTeamMark(identity.VisualId, team, leads));
        }));
    }
}
