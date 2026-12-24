//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

// The run clock waits while a talk is open, when anyone is there to read it.
[UsedImplicitly]
public sealed class DialogHandler : IScriptVerbHandler<DialogVerb>
{
    public void Handle(ScriptedInstanceRun run, DialogVerb verb)
    {
        if (run.IsDialogClosed(verb.Room, verb.Dialog))
        {
            return;
        }

        var room = run.Room(verb.Room);
        run.HoldRoomDialog(verb.Room, verb.Dialog);
        if (run.PlayersOf(room).Any())
        {
            run.PauseClock();
            room.OnlyPlayersAct = verb.StandStill;
        }

        run.Queue(async () =>
        {
            foreach (var player in run.PlayersOf(room).ToList())
            {
                await run.ShowDialogAsync(player, verb.Room, verb.Dialog);
            }
        });
    }
}
