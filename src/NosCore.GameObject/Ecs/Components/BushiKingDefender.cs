using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// The two sides of a Bushi King Defence raid, numbered as the raid's monsters carry them.
public enum BushiKingSide : byte
{
    Red = 1,
    Blue = 2
}

// A player's part in a Bushi King Defence raid. ActionPoints grows by ten with each soldier felled, StrikesAgainAt and
// SkillAgainAt are set after a strike and after the raid's skill until the next one is taken. FallsAt is set while a
// beaten player is held in place before the fall, RevivesAt from the fall until they stand up.
public readonly record struct BushiKingDefender(BushiKingSide Side, int ActionPoints = 0,
    Instant? StrikesAgainAt = null, Instant? SkillAgainAt = null,
    Instant? FallsAt = null, Instant? RevivesAt = null);
