//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SaveService
{
    public static class SaveServiceExtensions
    {
        // For saves the session itself did not ask for. A session still on the character screen
        // has nothing to save, and one handed to another channel no longer owns its character.
        public static async Task SaveIfLiveAsync(this ISaveService saveService, ClientSession session,
            CancellationToken cancellationToken = default)
        {
            using (await session.PacketLock.AcquireAsync(cancellationToken))
            {
                if (!session.HasPlayerEntity || session.IsHandedOver)
                {
                    return;
                }

                await saveService.SaveAsync(session);
            }
        }

        // The same with something else stored in the save's own transaction. False when neither was stored.
        public static async Task<bool> SaveIfLiveAsync(this ISaveService saveService, ClientSession session, Func<Task<bool>> alongside)
        {
            using (await session.PacketLock.AcquireAsync())
            {
                return session.HasPlayerEntity && !session.IsHandedOver && await saveService.SaveAsync(session, alongside);
            }
        }
    }
}
