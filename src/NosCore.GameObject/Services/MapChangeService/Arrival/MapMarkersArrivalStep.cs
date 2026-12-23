//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// The gates, portals and faction markers drawn on the map.
public sealed class MapMarkersArrivalStep(IScriptedInstanceService scriptedInstanceService, IFactionWarService factionWarService,
    IMinilandService minilandProvider) : IMapArrivalStep
{
    public int Order => -300;

    public async Task SendAsync(MapArrival arrival)
    {
        var (session, character, newMapInstance) = (arrival.Session, arrival.Character, arrival.To);
        if (newMapInstance.Kind.IsOpenWorld)
        {
            await session.SendPacketsAsync(scriptedInstanceService.GenerateWp(newMapInstance.Map.MapId, character.Level,
                character.CompletedTimeSpaces ?? ImmutableHashSet<short>.Empty));
            await session.SendPacketsAsync(scriptedInstanceService.GenerateRaidGates(newMapInstance.Map.MapId));
        }

        if (newMapInstance.IsAct4)
        {
            await session.SendPacketAsync(factionWarService.GenerateFc(character));
            if (factionWarService.GenerateRaidGate(character) is { } raidGate)
            {
                await session.SendPacketAsync(raidGate);
            }
        }

        var minilandPortals = minilandProvider
            .GetMinilandPortals(character.CharacterId)
            .Where(s => s.SourceMapInstanceId == newMapInstance.MapInstanceId)
            .ToList();
        if (minilandPortals.Count > 0)
        {
            await session.SendPacketsAsync(minilandPortals.Select(s => s.GenerateGp()));
        }
    }
}
