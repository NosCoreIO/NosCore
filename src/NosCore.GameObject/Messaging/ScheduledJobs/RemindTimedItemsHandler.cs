//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    // Refreshes the timers the client shows on each bonus item in use: the hours left, -1 for a permanent one.
    [UsedImplicitly]
    public sealed class RemindTimedItemsHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(RemindTimedItemsMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.AcquirePacketLockAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    var items = session.Character.StaticBonusList
                        .Where(s => s.DateEnd == null || s.DateEnd > now)
                        .Select(s => s.ItemVNum is { } vnum ? new UmiSubPacket
                        {
                            ItemVNum = vnum,
                            Time = s.DateEnd is { } end ? (int)Math.Ceiling((end - now).TotalHours) : -1
                        } : null)
                        .Where(i => i != null)
                        .ToList();
                    if (items.Count == 0)
                    {
                        continue;
                    }

                    await session.SendPacketAsync(new UmiPacket { Items = items });
                }
            }
        }
    }
}
