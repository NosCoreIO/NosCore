//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class BringEveryoneHandler : IScriptVerbHandler<BringEveryoneVerb>
{
    public void Handle(ScriptedInstanceRun run, BringEveryoneVerb verb)
    {
        var target = run.Room(verb.ToRoom);
        run.OnRoomLater(run.Room(verb.FromRoom), async () =>
        {
            foreach (var session in run.SessionsIn(verb.FromRoom).Where(s => s.Character.IsAlive))
            {
                await run.Host.MoveAsync(session, target, verb.To.X, verb.To.Y);
            }
        });
    }
}
