using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// Walking time the character has used that the time since its last accepted move has not yet
// covered, and the speed of its last walk at full speed, which packets already on their way may
// still claim for a moment after the speed drops.
public record struct WalkAllowanceComponent(double WalkMillisecondsOwed, byte EarlierSpeed, Instant EarlierSpeedUntil)
    : IMapScopedComponent<WalkAllowanceComponent>
{
    public static WalkAllowanceComponent Fresh => new(0, 0, Instant.MinValue);
}
