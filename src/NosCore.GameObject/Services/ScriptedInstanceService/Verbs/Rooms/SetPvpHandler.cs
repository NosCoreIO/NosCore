//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class SetPvpHandler : IScriptVerbHandler<SetPvpVerb>
{
    public void Handle(ScriptedInstanceRun run, SetPvpVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () =>
        {
            room.IsPvp = verb.IsPvp;
            return Task.CompletedTask;
        });
    }
}
