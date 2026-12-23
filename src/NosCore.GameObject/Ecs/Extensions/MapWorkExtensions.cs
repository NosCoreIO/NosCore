//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class MapWorkExtensions
    {
        // HP, MP and experience change on the entity's map executor, so a hit, a regeneration
        // tick, a potion and a reward never read and write over one another.
        public static Task OnMapAsync(this IAliveEntity entity, Func<Task> work)
        {
            var map = entity.MapInstance;
            return map == null ? work() : map.Executor.RunAsync(work);
        }

        public static Task<T> OnMapAsync<T>(this IAliveEntity entity, Func<Task<T>> work)
        {
            var map = entity.MapInstance;
            return map == null ? work() : map.Executor.RunAsync(work);
        }

        // What a run or an event pays changes on the player's map, as a kill's and a pickup's gains do, so the two
        // never write over each other. A player who moved while waiting for a map is followed to the next one.
        public static async Task OnPlayersMapAsync(this PlayerComponentBundle character, Func<Task> change)
        {
            while (character.MapInstance is { } map)
            {
                var started = false;
                try
                {
                    await map.Executor.RunAsync(() =>
                    {
                        if (character.MapInstance != map)
                        {
                            return Task.CompletedTask;
                        }

                        started = true;
                        return change();
                    });
                }
                catch (ObjectDisposedException) when (!started)
                {
                    // The map closed first: the player has left it, or has no other map to wait for.
                    if (character.MapInstance == map)
                    {
                        break;
                    }
                }

                if (started)
                {
                    return;
                }
            }

            await change();
        }
    }
}
