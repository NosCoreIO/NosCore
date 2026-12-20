//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

// Multiplies what the room's monsters give in experience and drops.
[UsedImplicitly]
public sealed class SetRatesHandler : IScriptVerbHandler<SetRatesVerb>
{
    public void Handle(ScriptedInstanceRun run, SetRatesVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () =>
        {
            room.XpRate = verb.Experience;
            room.DropRate = verb.Drops;
            return Task.CompletedTask;
        });
    }
}
