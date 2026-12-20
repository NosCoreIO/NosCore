//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class PlaceItemHandler : IScriptVerbHandler<PlaceItemVerb>
{
    public void Handle(ScriptedInstanceRun run, PlaceItemVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () => run.ItemThrow.PlaceAsync(room, verb.At, verb.VNum));
    }
}
