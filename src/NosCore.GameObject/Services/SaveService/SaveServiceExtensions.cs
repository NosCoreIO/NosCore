//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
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

        // For what is bought from another server. The gold is stored as spent before the purchase is made: a server that
        // stops in between never leaves the player with both. False when nothing was bought, and the gold is back.
        public static async Task<bool> PayThenAsync(this ISaveService saveService, ClientSession session, long gold, Func<Task<bool>> buy)
        {
            session.Character.Gold -= gold;
            var bought = false;
            try
            {
                bought = await saveService.SaveAsync(session) && await buy();
            }
            finally
            {
                if (!bought)
                {
                    session.Character.Gold += gold;
                }
            }

            return bought;
        }
    }
}
