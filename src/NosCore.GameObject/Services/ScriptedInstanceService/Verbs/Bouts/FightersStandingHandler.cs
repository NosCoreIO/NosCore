//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;

[UsedImplicitly]
public sealed class FightersStandingHandler : IScriptQueryHandler<FightersStandingQuery, int>
{
    public int Handle(ScriptedInstanceRun run, FightersStandingQuery query) => run.Host.FightersStanding(run, run.Room(query.Room));
}
