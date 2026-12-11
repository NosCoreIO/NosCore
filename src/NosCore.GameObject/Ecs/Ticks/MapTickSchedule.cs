//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.GameObject.Ecs.Ticks;

public sealed record MapTickSchedule(IReadOnlyList<IMapTick> Always, IReadOnlyList<IMapTick> Awake)
{
    public static MapTickSchedule None { get; } = new([], []);
}
