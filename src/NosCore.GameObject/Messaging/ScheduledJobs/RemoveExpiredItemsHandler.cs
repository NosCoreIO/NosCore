//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RemoveExpiredItemsHandler(ISessionRegistry sessionRegistry, IExpiredItemService expiredItemService)
    {
        [UsedImplicitly]
        public async Task Handle(RemoveExpiredItemsMessage _)
        {
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.PacketLock.AcquireAsync())
                {
                    if (!session.HasPlayerEntity || !session.GameStarted)
                    {
                        continue;
                    }

                    await expiredItemService.RemoveExpiredAsync(session.Character);
                }
            }
        }
    }
}
