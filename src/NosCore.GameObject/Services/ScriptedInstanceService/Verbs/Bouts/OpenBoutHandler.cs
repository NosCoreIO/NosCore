//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;

[UsedImplicitly]
public sealed class OpenBoutHandler : IScriptVerbHandler<OpenBoutVerb>
{
    public void Handle(ScriptedInstanceRun run, OpenBoutVerb verb) => run.Host.OpenBout(run, run.Room(verb.Room));
}
