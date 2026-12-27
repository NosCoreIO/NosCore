//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Diagnostics.CodeAnalysis;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Keeps the AggroComponent on the mob's ECS entity. The leash is refreshed by blows between the
// mob and its target only, giving the AI ~16s grace before forgetting a target that got away,
// whoever else hits the mob meanwhile.
public sealed class AggroService(IClock clock) : IAggroService
{
    private static readonly Duration LeashDuration = Duration.FromSeconds(16);

    // Counted in the traces: the longer a mob has struck nobody, the more often it has turned by its next blow.
    private static readonly Duration WeighsAgainAfter = Duration.FromSeconds(3);

    public AggroSnapshot Current(IAliveEntity entity)
    {
        if (!TryReadAggro(entity, out var aggro, out _, out _))
        {
            return default;
        }

        var now = clock.GetCurrentInstant();
        if (aggro.UntilLeash <= now || aggro.TargetVisualId == 0)
        {
            return default;
        }
        return new AggroSnapshot(aggro.TargetVisualType, aggro.TargetVisualId, true);
    }

    public void Engage(IAliveEntity mob, IAliveEntity target)
    {
        if (!TryReadAggro(mob, out var aggro, out var world, out var handle)) return;

        var now = clock.GetCurrentInstant();
        var isFighting = aggro.TargetVisualId != 0 && aggro.UntilLeash > now;
        if (!isFighting)
        {
            world.SetComponent(handle, new AggroComponent(target.VisualType, target.VisualId, now.Plus(LeashDuration)));
        }
        else if (aggro.TargetVisualId == target.VisualId && aggro.TargetVisualType == target.VisualType)
        {
            world.SetComponent(handle, aggro with { UntilLeash = now.Plus(LeashDuration) });
        }
    }

    public void TurnOn(IAliveEntity mob, IAliveEntity target)
    {
        if (!TryReadAggro(mob, out var aggro, out var world, out var handle)) return;

        world.SetComponent(handle, new AggroComponent(target.VisualType, target.VisualId,
            clock.GetCurrentInstant().Plus(LeashDuration), aggro.WeighsAgainAt));
    }

    public bool TryDistract(IAliveEntity mob)
    {
        if (!TryReadAggro(mob, out var aggro, out var world, out var handle)) return false;

        var now = clock.GetCurrentInstant();
        if (now < aggro.WeighsAgainAt) return false;

        world.SetComponent(handle, aggro with { WeighsAgainAt = now.Plus(WeighsAgainAfter) });
        return true;
    }

    public void KeepFighting(IAliveEntity mob, Shared.Enumerations.VisualType targetType, long targetId)
    {
        if (!TryReadAggro(mob, out var aggro, out var world, out var handle)) return;

        var now = clock.GetCurrentInstant();
        if (aggro.UntilLeash <= now || aggro.TargetVisualId != targetId || aggro.TargetVisualType != targetType)
        {
            return;
        }

        world.SetComponent(handle, aggro with { UntilLeash = now.Plus(LeashDuration), WeighsAgainAt = default });
    }

    public void Clear(IAliveEntity mob)
    {
        if (!TryReadAggro(mob, out _, out var world, out var handle)) return;
        world.SetComponent(handle, new AggroComponent(Shared.Enumerations.VisualType.Object, 0, Instant.MinValue));
    }

    private static bool TryReadAggro(IAliveEntity entity, out AggroComponent aggro, [NotNullWhen(true)] out MapWorld? world, out Arch.Core.Entity handle)
    {
        switch (entity)
        {
            case MonsterComponentBundle m:
                {
                    var c = m.World.TryGetComponent<AggroComponent>(m.Entity);
                    if (c.HasValue) { aggro = c.Value; world = m.World; handle = m.Entity; return true; }
                    break;
                }
            case NpcComponentBundle n:
                {
                    var c = n.World.TryGetComponent<AggroComponent>(n.Entity);
                    if (c.HasValue) { aggro = c.Value; world = n.World; handle = n.Entity; return true; }
                    break;
                }
        }
        aggro = default;
        world = null;
        handle = default;
        return false;
    }
}
