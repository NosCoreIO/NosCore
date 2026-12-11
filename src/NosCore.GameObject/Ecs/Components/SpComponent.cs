using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// IsDrainingPoints is what the client was last told about the drain, so only a change is sent.
// UnsentDrainSeconds counts the drained seconds the client has not been sent an `sp` for yet.
public record struct SpComponent(short SpCooldown, int SpPoint, int SpAdditionPoint, Instant SpPointsRefilledAt = default, bool IsDrainingPoints = false,
    byte UnsentDrainSeconds = 0);
