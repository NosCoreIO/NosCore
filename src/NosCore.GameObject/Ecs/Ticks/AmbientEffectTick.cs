//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Systems;
using NosCore.Networking;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(210)]
public sealed class AmbientEffectTick : IMapTick
{
    private readonly AmbientEffectSystem _system = new();
    private readonly List<EffectPacket> _due = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _due.Clear();
        _system.TakeDue(map.EcsWorld, now, _due);
        foreach (var effect in _due)
        {
            await map.SendPacketAsync(effect);
        }
    }
}
