//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Map;
using NosCore.Networking;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

[UsedImplicitly]
public sealed class RemoveButtonHandler : IScriptVerbHandler<RemoveButtonVerb>
{
    public void Handle(ScriptedInstanceRun run, RemoveButtonVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () =>
            room.Buttons.TryRemove(verb.Button, out var removed)
                ? room.SendPacketAsync(removed.GenerateOut())
                : Task.CompletedTask);
    }
}
