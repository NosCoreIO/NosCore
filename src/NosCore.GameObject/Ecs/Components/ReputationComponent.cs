using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// DignityHalfPoint holds the half point of dignity a kill earned before the next one completes it.
public record struct ReputationComponent(long Reputation, short Dignity, short Compliment, bool DignityHalfPoint = false,
    long MonthlyReputation = 0, Instant RankingMonthAt = default, long LastMonthReputation = 0, short LastMonthCompliment = 0);
