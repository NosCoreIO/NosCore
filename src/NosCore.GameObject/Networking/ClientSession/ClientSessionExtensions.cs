//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    public static class ClientSessionExtensions
    {
        // A player can leave while the ones before them are served, or halfway through their own turn. The others
        // still get theirs.
        public static async Task ForEachPlayerAsync(this IEnumerable<ClientSession> sessions,
            Func<ClientSession, PlayerComponentBundle, Task> serve)
        {
            foreach (var session in sessions.ToList())
            {
                await ServeAsync(session, serve);
            }
        }

        // The same for what a player must not lose by leaving: nobody waits for their turn, and who leaves meanwhile is
        // served first.
        public static async Task ForEveryPlayerAtOnceAsync(this IEnumerable<ClientSession> sessions,
            Func<ClientSession, PlayerComponentBundle, Task> serve)
        {
            var players = sessions.ToList();
            var served = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            players.ForEach(session => session.Departure.WaitFor(served.Task));
            try
            {
                await Task.WhenAll(players.Select(session => ServeAsync(session, serve)));
            }
            finally
            {
                served.SetResult();
            }
        }

        private static async Task ServeAsync(ClientSession session, Func<ClientSession, PlayerComponentBundle, Task> serve)
        {
            if (!session.TryGetCharacter(out var player))
            {
                return;
            }

            try
            {
                await serve(session, player);
            }
            catch (Exception) when (!session.HasPlayerEntity)
            {
            }
        }
    }
}
