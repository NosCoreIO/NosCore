using System.Collections.Generic;
using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

public sealed record CachedPath(short TargetX, short TargetY, List<(short X, short Y)> Path, Instant LastStepAt,
    bool Unreachable);

public record struct ChasePathComponent(CachedPath? ChasePath) : IMapScopedComponent<ChasePathComponent>
{
    public static ChasePathComponent Fresh => new(null);
}
