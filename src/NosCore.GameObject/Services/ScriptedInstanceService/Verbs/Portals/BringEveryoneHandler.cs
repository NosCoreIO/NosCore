//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Linq;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class BringEveryoneHandler : IScriptVerbHandler<BringEveryoneVerb>
{
    public void Handle(ScriptedInstanceRun run, BringEveryoneVerb verb)
    {
        var target = run.Room(verb.ToRoom);
        run.OnRoomLater(run.Room(verb.FromRoom), () => run.SessionsIn(verb.FromRoom).WherePlayer(p => p.IsAlive)
            .ForEachPlayerAsync((session, _) => run.Host.MoveAsync(session, target, verb.To.X, verb.To.Y)));
    }
}
