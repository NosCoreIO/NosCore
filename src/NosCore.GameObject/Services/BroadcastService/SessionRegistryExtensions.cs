//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.BroadcastService
{
    public static class SessionRegistryExtensions
    {
        // A session is registered before its player has entered and stays so while the player leaves.
        public static bool TryGetCharacter(this ISessionRegistry sessionRegistry, long characterId, out PlayerComponentBundle character)
        {
            character = default;
            return sessionRegistry.GetSessionByCharacterId(characterId)?.TryGetCharacter(out character) == true;
        }

        // Whoever is in the game among them, in the same order. A session is not while it is still loading in, and
        // moving its player then would cross its own entry.
        public static IEnumerable<ClientSession> GetSessionsOf(this ISessionRegistry sessionRegistry, IEnumerable<long> characterIds) =>
            characterIds.Select(sessionRegistry.GetSessionByCharacterId).OfType<ClientSession>().Where(s => s.IsInGame);

        // Runs the step for every session that has a character in the world, holding that session's packet lock.
        public static async Task ForEachPlayerAsync(this ISessionRegistry sessionRegistry, Func<ClientSession, Task> step)
        {
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.PacketLock.AcquireAsync())
                {
                    if (session.HasPlayerEntity)
                    {
                        await step(session);
                    }
                }
            }
        }
    }
}
