//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Lockers;

[UsedImplicitly]
public sealed class SetLockerHandler : IScriptVerbHandler<SetLockerVerb>
{
    public void Handle(ScriptedInstanceRun run, SetLockerVerb verb) =>
        run.SetLocker(verb.Room, verb.Count, verb.CountedVNum, verb.Targets);
}
