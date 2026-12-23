//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class ThrowWhereFellHandler : IScriptVerbHandler<ThrowWhereFellVerb>
{
    public void Handle(ScriptedInstanceRun run, ThrowWhereFellVerb verb)
    {
        if (!run.LastFalls.TryGetValue((verb.Room, verb.VNum), out var cell))
        {
            return;
        }

        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () => run.ItemThrow.ThrowAsync(room, cell, verb.Spread, verb.Piles));
    }
}
