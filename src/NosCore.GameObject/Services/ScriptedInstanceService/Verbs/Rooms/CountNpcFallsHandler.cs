//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

[UsedImplicitly]
public sealed class CountNpcFallsHandler : IScriptVerbHandler<CountNpcFallsVerb>
{
    public void Handle(ScriptedInstanceRun run, CountNpcFallsVerb verb) => run.NpcFallsCounted.Add(verb.Room);
}
