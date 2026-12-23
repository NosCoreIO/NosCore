using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// Set on a time-space monster whose kills its room's locker or the run's kill objective counts.
public record struct ObjectiveMarkComponent(bool IsObjective, Instant ObjectiveMarkPlayed = default);
