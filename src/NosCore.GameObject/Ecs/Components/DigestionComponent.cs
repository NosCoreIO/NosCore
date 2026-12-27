using System.Threading;
using NodaTime;
using NosCore.GameObject.Services.DigestionService;

namespace NosCore.GameObject.Ecs.Components;

public record struct DigestionComponent(DigestionState Digestion, int Fullness = 0);

// Shared by reference: item use fills it from a message handler while the map loop drains it.
public sealed class DigestionState
{
    public DigestionSchedule Food { get; } = new();

    public DigestionPool Snack { get; } = new();

    public int FullnessTicks { get; set; }

    public int UnsentFullnessLoss { get; set; }

    public bool HasCombatLoss { get; set; }

    public Instant LastTick { get; set; }

    public SemaphoreSlim Lock { get; } = new(1, 1);
}
