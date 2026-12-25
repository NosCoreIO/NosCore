//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

[UsedImplicitly]
public sealed class AnnounceHandler : IScriptVerbHandler<AnnounceVerb>
{
    public void Handle(ScriptedInstanceRun run, AnnounceVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () => run.AnnounceAsync(room, verb.Message));
    }
}
