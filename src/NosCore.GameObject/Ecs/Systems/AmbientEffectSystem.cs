//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Ecs.Systems;

public class AmbientEffectSystem
{
    // Pulsed every five seconds by a monster a time-space waits for, beside any other effect it plays.
    public const short ObjectiveMarkEffect = 824;
    private static readonly Duration ObjectiveMarkDelay = Duration.FromMilliseconds(5000);

    // Replayed on each of two spouses for as long as they are in one group, beside the worn amulet's effect.
    public const short CoupleEffect = 881;
    private static readonly Duration CoupleEffectDelay = Duration.FromMilliseconds(5000);

    private readonly QueryDescription _effectQuery = new QueryDescription()
        .WithAll<EntityIdentityComponent, EffectComponent, HealthComponent>();

    private readonly QueryDescription _objectiveQuery = new QueryDescription()
        .WithAll<EntityIdentityComponent, ObjectiveMarkComponent, HealthComponent>();

    private readonly QueryDescription _coupleQuery = new QueryDescription()
        .WithAll<EntityIdentityComponent, PlayerSocialComponent, PlayerContextComponent, CoupleEffectComponent, HealthComponent>();

    public void TakeDue(MapWorld world, Instant now, List<EffectPacket> due)
    {
        world.Exclusive(w => w.Query(in _effectQuery, (Entity entity, ref EntityIdentityComponent identity, ref EffectComponent effect, ref HealthComponent health) =>
        {
            if (effect.Effect <= 0 || !health.IsAlive
                || now - effect.LastPlayed < Duration.FromMilliseconds(effect.EffectDelay))
            {
                return;
            }

            effect = effect with { LastPlayed = now };
            due.Add(new EffectPacket { EffectType = identity.VisualType, VisualEntityId = identity.VisualId, Id = effect.Effect });
        }));
        world.Exclusive(w => w.Query(in _objectiveQuery, (Entity entity, ref EntityIdentityComponent identity, ref ObjectiveMarkComponent mark, ref HealthComponent health) =>
        {
            if (!mark.IsObjective || !health.IsAlive || now - mark.ObjectiveMarkPlayed < ObjectiveMarkDelay)
            {
                return;
            }

            mark = mark with { ObjectiveMarkPlayed = now };
            due.Add(new EffectPacket { EffectType = identity.VisualType, VisualEntityId = identity.VisualId, Id = ObjectiveMarkEffect });
        }));
        world.Exclusive(w => w.Query(in _coupleQuery, (Entity entity, ref EntityIdentityComponent identity, ref PlayerSocialComponent social,
            ref PlayerContextComponent context, ref CoupleEffectComponent couple, ref HealthComponent health) =>
        {
            if (social.SpouseId is not { } spouseId || !health.IsAlive || now - couple.CoupleEffectPlayed < CoupleEffectDelay
                || !context.Group.IsMember(spouseId))
            {
                return;
            }

            couple = new CoupleEffectComponent(now);
            due.Add(new EffectPacket { EffectType = identity.VisualType, VisualEntityId = identity.VisualId, Id = CoupleEffect });
        }));
    }
}
