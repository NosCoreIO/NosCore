using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// The two sides of a Bushi King Defence raid, numbered as the raid's monsters carry them.
public enum BushiKingSide : byte
{
    Red = 1,
    Blue = 2
}

// A player's part in a Bushi King Defence raid. ActionPoints grows by ten with each soldier felled, StrikesAgainAt and
// SkillAgainAt are set after a strike and after the raid's skill until the next one is taken.
public readonly record struct BushiKingDefender(BushiKingSide Side, int ActionPoints = 0,
    Instant? StrikesAgainAt = null, Instant? SkillAgainAt = null);
