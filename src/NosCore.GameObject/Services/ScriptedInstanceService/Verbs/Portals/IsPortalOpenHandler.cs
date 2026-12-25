//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class IsPortalOpenHandler : IScriptQueryHandler<IsPortalOpenQuery, bool>
{
    public bool Handle(ScriptedInstanceRun run, IsPortalOpenQuery query)
    {
        var to = run.Room(query.ToRoom).MapInstanceId;
        return run.Room(query.FromRoom).Portals.Any(s => s.DestinationMapInstanceId == to && s.Type is PortalType.Open or PortalType.TsNormal);
    }
}
