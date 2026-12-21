//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;

[UsedImplicitly]
public sealed class EndBoutHandler : IScriptVerbHandler<EndBoutVerb>
{
    public void Handle(ScriptedInstanceRun run, EndBoutVerb verb) => run.Host.EndBout(run, run.Room(verb.Room));
}
