//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class WasClearedHandler : IScriptQueryHandler<WasClearedQuery, bool>
{
    public bool Handle(ScriptedInstanceRun run, WasClearedQuery query) => run.Cleared.Contains(query.Room);
}
