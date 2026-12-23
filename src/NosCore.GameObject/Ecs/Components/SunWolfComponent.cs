//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// The id of the wolf beside the player on this map, 0 when none.
public record struct SunWolfComponent(int SunWolfId) : IMapScopedComponent<SunWolfComponent>
{
    public static SunWolfComponent Fresh => default;
}
