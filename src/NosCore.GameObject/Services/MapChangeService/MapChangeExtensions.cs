//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.MapChangeService;

public static class MapChangeExtensions
{
    // Out of an instance, to the open-world cell the player left to enter it.
    public static Task BringHomeAsync(this IMapChangeService mapChangeService, ClientSession session)
    {
        var player = session.Character;
        return mapChangeService.BringBackAsync(session, player.MapId, player.MapX, player.MapY);
    }

    // A fallen player stands up on arrival, with one HP and one MP: back on their feet any sooner, whatever
    // killed them could kill them again before they are gone.
    public static async Task BringBackAsync(this IMapChangeService mapChangeService, ClientSession session, short mapId, short x, short y)
    {
        var player = session.Character;
        var hasFallen = !player.IsAlive;
        if (hasFallen)
        {
            await player.OnMapAsync(() =>
            {
                player.SetVitals(1, 1);
                return Task.CompletedTask;
            });
        }

        await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        if (hasFallen && session.HasPlayerEntity)
        {
            await player.ReviveAsync(fully: false);
        }
    }
}
