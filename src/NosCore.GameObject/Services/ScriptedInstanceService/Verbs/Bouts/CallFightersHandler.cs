//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;

[UsedImplicitly]
public sealed class CallFightersHandler : IScriptQueryHandler<CallFightersQuery, bool>
{
    public bool Handle(ScriptedInstanceRun run, CallFightersQuery query) => run.Host.CallFighters(run, run.Room(query.Room));
}
