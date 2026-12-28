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
        var from = run.Room(verb.FromRoom);
        var target = run.Room(verb.ToRoom);
        run.OnRoomLater(from, () => run.SessionsIn(verb.FromRoom)
            .ForEachPlayerAsync((session, _) => run.Host.MoveAsync(session, from, target, verb.To.X, verb.To.Y)));
    }
}
