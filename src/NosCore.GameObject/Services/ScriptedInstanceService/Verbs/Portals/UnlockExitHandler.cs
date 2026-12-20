//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class UnlockExitHandler : IScriptVerbHandler<UnlockExitVerb>
{
    public void Handle(ScriptedInstanceRun run, UnlockExitVerb verb) =>
        run.RetypePortalsLater(run.Room(verb.Room), portal => portal.Type == PortalType.TsEndClosed, PortalType.TsEnd);
}
