//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Systems;
using NosCore.Networking;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Ticks;

// Also while asleep, so nobody arriving sees an expired drop. Time-space rooms keep theirs.
[MapTick(20, WhileAsleep = true)]
public sealed class MapItemDespawnTick : IMapTick
{
    private readonly MapItemDespawnSystem _system = new();
    private readonly List<long> _despawned = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        if (map.MapInstanceType == MapInstanceType.TimeSpaceInstance)
        {
            return;
        }

        _despawned.Clear();
        _system.TakeExpired(map.EcsWorld, now, _despawned);
        if (_despawned.Count > 0)
        {
            await map.SendPacketsAsync(_despawned.Select(visualId => new OutPacket { VisualType = VisualType.Object, VisualId = visualId }));
        }
    }
}
