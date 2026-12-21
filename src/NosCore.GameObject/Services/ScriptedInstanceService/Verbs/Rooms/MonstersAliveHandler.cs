//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class MonstersAliveHandler : IScriptQueryHandler<MonstersAliveQuery, int>
{
    public int Handle(ScriptedInstanceRun run, MonstersAliveQuery query) => run.AliveByRoom.GetValueOrDefault(query.Room);
}
