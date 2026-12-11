//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Systems;
using NosCore.Networking;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(10, WhileAsleep = true)]
public sealed class NpcExpiryTick : IMapTick
{
    private readonly NpcExpirySystem _system = new();
    private readonly List<Entity> _expired = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _expired.Clear();
        _system.TakeExpired(map.EcsWorld, now, _expired);
        foreach (var entity in _expired)
        {
            var npc = new NpcComponentBundle(entity, map.EcsWorld);
            var visualId = npc.VisualId;
            if (map.RemoveNpc(npc))
            {
                await map.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = visualId });
            }
        }
    }
}
