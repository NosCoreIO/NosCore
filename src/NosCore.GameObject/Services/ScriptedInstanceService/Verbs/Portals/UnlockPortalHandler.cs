//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class UnlockPortalHandler : IScriptVerbHandler<UnlockPortalVerb>
{
    public void Handle(ScriptedInstanceRun run, UnlockPortalVerb verb)
    {
        var to = run.Room(verb.ToRoom).MapInstanceId;
        run.RetypePortalsLater(run.Room(verb.FromRoom),
            portal => portal.DestinationMapInstanceId == to && portal.Type != PortalType.Open, PortalType.Open);
    }
}
