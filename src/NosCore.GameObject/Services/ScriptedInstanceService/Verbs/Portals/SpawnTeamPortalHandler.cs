//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Map;
using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

// A raid portal inside one room: whoever steps on it brings the whole room along (CarryRoomAsync).
[UsedImplicitly]
public sealed class SpawnTeamPortalHandler : IScriptVerbHandler<SpawnTeamPortalVerb>
{
    public void Handle(ScriptedInstanceRun run, SpawnTeamPortalVerb verb)
    {
        var room = run.Room(verb.Room);
        run.AddPortalLater(room, new Portal
        {
            PortalId = run.NextPortalId(),
            SourceMapId = room.Map.MapId,
            SourceX = verb.At.X,
            SourceY = verb.At.Y,
            SourceMapInstanceId = room.MapInstanceId,
            DestinationMapId = room.Map.MapId,
            DestinationX = verb.Arrival.X,
            DestinationY = verb.Arrival.Y,
            DestinationMapInstanceId = room.MapInstanceId,
            Type = PortalType.Raid
        });
    }
}
