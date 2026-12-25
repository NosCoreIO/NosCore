//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class LockPortalHandler : IScriptVerbHandler<LockPortalVerb>
{
    public void Handle(ScriptedInstanceRun run, LockPortalVerb verb)
    {
        var to = run.Room(verb.ToRoom).MapInstanceId;
        run.RetypePortalsLater(run.Room(verb.FromRoom),
            portal => portal.DestinationMapInstanceId == to && portal.Type is PortalType.Open or PortalType.TsNormal, PortalType.Closed);
    }
}
