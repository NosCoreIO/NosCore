namespace NosCore.GameObject.Ecs.Components;

// How many of the deaths that end its mode (BCard 41/51) a monster has seen since it appeared.
public record struct ModeCallsComponent(int ModeCalls);
