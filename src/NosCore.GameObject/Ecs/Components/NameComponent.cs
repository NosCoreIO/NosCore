namespace NosCore.GameObject.Ecs.Components;

// NamePrefix is put before the name wherever others see the player, such as a moderator's support tag.
public record struct NameComponent(string Name, string NamePrefix);
