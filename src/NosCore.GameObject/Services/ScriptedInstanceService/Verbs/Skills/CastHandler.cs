//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

[UsedImplicitly]
public sealed class CastHandler : IScriptVerbHandler<CastVerb>
{
    public void Handle(ScriptedInstanceRun run, CastVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () =>
        {
            foreach (var monster in room.EnumerateMonsters().Where(m => m.VNum == verb.VNum && m.IsAlive).ToList())
            {
                monster.OrderedSkill = verb.Skill;
            }

            return Task.CompletedTask;
        });
    }
}
