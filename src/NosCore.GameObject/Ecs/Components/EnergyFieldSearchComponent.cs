//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Components;

// Where this map's hidden time-space lies for its searcher: picked by the first search and kept until a
// stone is raised on it or the searcher leaves the map.
public record struct EnergyFieldSearchComponent(bool HasEnergyField, short EnergyFieldX, short EnergyFieldY, bool EnergyFieldFound)
    : IMapScopedComponent<EnergyFieldSearchComponent>
{
    public static EnergyFieldSearchComponent Fresh => new(false, 0, 0, false);
}
