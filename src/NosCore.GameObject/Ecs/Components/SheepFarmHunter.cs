using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// A player's standing in a Sheep Farm raid. CatchesAgainAt is set after a catch until the player may catch
// again, RevivesAt while they are down, ScoredAt when the score last changed.
public readonly record struct SheepFarmHunter(int Score = 0, int Sheep = 0, int Kills = 0,
    Instant? CatchesAgainAt = null, Instant? RevivesAt = null, Instant? ScoredAt = null);
