//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// The cell a player stored with a "teleport to the saved location" skill, on the map they stand on.
public record struct TeleportMarkComponent(bool HasTeleportMark, short TeleportMarkX, short TeleportMarkY) : IMapScopedComponent<TeleportMarkComponent>
{
    public static TeleportMarkComponent Fresh => new(false, 0, 0);
}
