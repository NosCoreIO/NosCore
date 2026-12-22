//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// One part of what a player is sent on arriving on a map. Steps run by ascending Order: those below zero
// before the player is registered on the map and announced to it, the others after.
public interface IMapArrivalStep
{
    int Order { get; }

    Task SendAsync(MapArrival arrival);
}
