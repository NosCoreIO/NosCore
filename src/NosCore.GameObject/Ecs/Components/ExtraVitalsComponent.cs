namespace NosCore.GameObject.Ecs.Components;

// HP and MP from snacks, kept apart from the bars and spent before them.
public record struct ExtraVitalsComponent(int ExtraHp, int ExtraMp);
