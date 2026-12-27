using NodaTime;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// Target is whatever the bar's follow-up acts on - an item, a friend, a mate - compared by value.
public record struct PendingDelayComponent(DelayPacketType? PendingDelayType, Duration PendingDelayLength, Instant PendingDelayReadyAt,
    object? PendingDelayTarget) : IMapScopedComponent<PendingDelayComponent>
{
    public static PendingDelayComponent Fresh => new(null, Duration.Zero, Instant.MinValue, null);
}
