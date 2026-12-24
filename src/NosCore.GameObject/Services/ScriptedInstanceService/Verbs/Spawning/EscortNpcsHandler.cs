//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class EscortNpcsHandler : IScriptVerbHandler<EscortNpcsVerb>
{
    public void Handle(ScriptedInstanceRun run, EscortNpcsVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () =>
        {
            foreach (var npc in room.EnumerateNpcs().Where(n => n.VNum == verb.VNum && n is { IsAlive: true, IsEscort: false }).ToList())
            {
                run.MakeEscort(room, npc);
            }

            return Task.CompletedTask;
        });
    }
}
