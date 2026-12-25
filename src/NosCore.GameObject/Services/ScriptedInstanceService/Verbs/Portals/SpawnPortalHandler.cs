//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Map;
using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class SpawnPortalHandler : IScriptVerbHandler<SpawnPortalVerb>
{
    public void Handle(ScriptedInstanceRun run, SpawnPortalVerb verb)
    {
        var from = run.Room(verb.FromRoom);
        var to = run.Room(verb.ToRoom);
        run.AddPortalLater(from, new Portal
        {
            PortalId = run.NextPortalId(),
            SourceMapId = from.Map.MapId,
            SourceX = verb.At.X,
            SourceY = verb.At.Y,
            SourceMapInstanceId = from.MapInstanceId,
            DestinationMapId = to.Map.MapId,
            DestinationX = verb.Arrival.X,
            DestinationY = verb.Arrival.Y,
            DestinationMapInstanceId = to.MapInstanceId,
            Type = verb.Locked ? PortalType.Closed : PortalType.TsNormal
        });
    }
}
