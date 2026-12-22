//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

public sealed class PartyIndexArrivalStep : IMapArrivalStep
{
    public int Order => -200;

    public Task SendAsync(MapArrival arrival) =>
        arrival.Group is { Type: GroupType.Group, Count: > 1 } group
            ? arrival.To.SendPacketAsync(group.GeneratePidx(arrival.Character))
            : Task.CompletedTask;
}
