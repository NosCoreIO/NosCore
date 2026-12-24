using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// How often a harvestable object has given its item since the first harvest of its current period.
public record struct HarvestComponent(Instant HarvestsSince, int Harvests);
