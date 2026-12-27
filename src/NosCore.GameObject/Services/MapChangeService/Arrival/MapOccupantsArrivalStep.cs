//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// The players already on the map, with their mates, effects and shops.
public sealed class MapOccupantsArrivalStep(ISessionRegistry sessionRegistry, IPartnerSkillCatalog partnerSkillCatalog) : IMapArrivalStep
{
    // Once the arriving player hears the map's broadcasts, so whoever comes or goes meanwhile is not missed.
    public int Order => 0;

    public async Task SendAsync(MapArrival arrival)
    {
        var session = arrival.Session;
        var mapInstanceId = arrival.To.MapInstanceId;
        // Players leave as the map's own work, so nobody read here has gone by the time they are sent. Someone logging out
        // was announced gone before their entity goes.
        await arrival.To.Executor.RunAsync(() => session.SendPacketsAsync(sessionRegistry
            .GetSessions(s => s.HasPlayerEntity && s != session && s.Character.MapInstanceId == mapInstanceId)
            .Characters()
            .Where(other => !other.IsDisconnecting)
            .SelectMany(DescribeTo)
            .ToList()));

        IEnumerable<IPacket> DescribeTo(PlayerComponentBundle otherCharacter)
        {
            foreach (var packet in otherCharacter.Look.Introduce(arrival.ArrivedAt))
            {
                yield return packet;
            }

            if (!otherCharacter.Invisible)
            {
                foreach (var packet in otherCharacter.Mates.Values.SelectMany(mate => mate.Introduce(otherCharacter, partnerSkillCatalog)))
                {
                    yield return packet;
                }
            }
        }
    }
}
