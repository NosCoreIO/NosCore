//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

[UsedImplicitly]
public sealed class LockerLeftHandler : IScriptQueryHandler<LockerLeftQuery, int>
{
    public int Handle(ScriptedInstanceRun run, LockerLeftQuery query) => run.LockerOf(query.Room).Left;
}
