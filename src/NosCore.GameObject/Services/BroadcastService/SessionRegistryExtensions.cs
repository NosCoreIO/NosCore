//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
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
