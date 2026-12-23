//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Ecs.Systems;

public class SkillResetSystem
{
    private readonly QueryDescription _pendingQuery =
        new QueryDescription().WithAll<SkillResetComponent>().WithNone<MateStateComponent>();

    private readonly QueryDescription _pendingMateQuery =
        new QueryDescription().WithAll<SkillResetComponent, MateStateComponent>();

    // Claims every skill whose cooldown has run out, so each reset is handed out once.
    public void TakeReady(MapWorld world, Instant now, List<(Entity Entity, long CastId)> ready)
    {
        world.Exclusive(w => w.Query(in _pendingQuery, (Entity entity, ref SkillResetComponent resets) =>
        {
            if (resets.PendingResets.Count == 0)
            {
                return;
            }

            foreach (var castId in Claim(resets, now))
            {
                ready.Add((entity, castId));
            }
        }));
    }

    // The same for the slots of pets' and partners' skill bars, each with the owner to tell.
    public void TakeReadyMateSlots(MapWorld world, Instant now, List<(long OwnerId, MateType Mate, short Slot)> ready)
    {
        world.Exclusive(w => w.Query(in _pendingMateQuery, (ref SkillResetComponent resets, ref MateStateComponent mate) =>
        {
            if (resets.PendingResets.Count == 0)
            {
                return;
            }

            foreach (var slot in Claim(resets, now))
            {
                ready.Add((mate.OwnerId, mate.Mate.MateType, (short)slot));
            }
        }));
    }

    // A recast that moved the deadline in the meantime keeps its entry.
    private static IEnumerable<long> Claim(SkillResetComponent resets, Instant now)
    {
        foreach (var (key, readyAt) in resets.PendingResets)
        {
            if (readyAt <= now && resets.PendingResets.Remove(key))
            {
                yield return key;
            }
        }
    }
}
