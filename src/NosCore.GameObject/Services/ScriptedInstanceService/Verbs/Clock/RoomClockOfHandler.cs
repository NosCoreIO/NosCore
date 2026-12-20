//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

[UsedImplicitly]
public sealed class RoomClockOfHandler : IScriptQueryHandler<RoomClockOfQuery, RoomClock?>
{
    public RoomClock? Handle(ScriptedInstanceRun run, RoomClockOfQuery query) =>
        run.RoomClocks.TryGetValue(query.Room, out var clock) ? clock : null;
}
