//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Ecs.Ticks;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MapTickAttribute(int order) : Attribute
{
    public int Order { get; } = order;

    // Runs on a map nobody is on as well, such as expiries a newcomer must not see.
    public bool WhileAsleep { get; init; }
}
