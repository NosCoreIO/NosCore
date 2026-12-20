//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
    }
}
