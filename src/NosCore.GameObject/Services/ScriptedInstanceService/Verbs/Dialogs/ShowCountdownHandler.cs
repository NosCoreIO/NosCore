//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

[UsedImplicitly]
public sealed class ShowCountdownHandler : IScriptVerbHandler<ShowCountdownVerb>
{
    public void Handle(ScriptedInstanceRun run, ShowCountdownVerb verb)
    {
        var room = run.Room(verb.Room);
        run.Queue(() => run.Host.CountdownAsync(run, room, verb.Length));
    }
}
