//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class ThrowHandler : IScriptVerbHandler<ThrowVerb>
{
    public void Handle(ScriptedInstanceRun run, ThrowVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () => run.ItemThrow.ThrowAsync(room, verb.Around, verb.Spread, verb.Piles));
    }
}
