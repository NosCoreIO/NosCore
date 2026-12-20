//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

// Dismissed monsters do not count.
[UsedImplicitly]
public sealed class KillsInHandler : IScriptQueryHandler<KillsInQuery, int>
{
    public int Handle(ScriptedInstanceRun run, KillsInQuery query) => run.KilledByRoom.GetValueOrDefault(query.Room);
}
