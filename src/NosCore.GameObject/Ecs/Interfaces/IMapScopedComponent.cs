//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Interfaces;

// State that belongs to the map the entity stands on: when the entity moves to another map,
// the generated bundle CopyTo gives it Fresh instead of the value it had.
public interface IMapScopedComponent<TSelf> where TSelf : struct, IMapScopedComponent<TSelf>
{
    static abstract TSelf Fresh { get; }
}
