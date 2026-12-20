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
public sealed class SpawnExitHandler : IScriptVerbHandler<SpawnExitVerb>
{
    public void Handle(ScriptedInstanceRun run, SpawnExitVerb verb)
    {
        run.HasExit = true;
        var room = run.Room(verb.Room);
        run.AddPortalLater(room, new Portal
        {
            PortalId = run.NextPortalId(),
            SourceMapId = room.Map.MapId,
            SourceX = verb.At.X,
            SourceY = verb.At.Y,
            SourceMapInstanceId = room.MapInstanceId,
            DestinationMapId = room.Map.MapId,
            Type = verb.Locked ? PortalType.TsEndClosed : PortalType.TsEnd
        });
    }
}
