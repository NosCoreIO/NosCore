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
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    // Refreshes the timers the client shows on each bonus item in use (the hours left, -1 for a permanent one),
    // then tells the player how many minutes each buff started by an item has left.
    [UsedImplicitly]
    public sealed class RemindTimedItemsHandler(IClock clock, ISessionRegistry sessionRegistry, IBuffService buffService)
    {
        [UsedImplicitly]
        public async Task Handle(RemindTimedItemsMessage _)
        {
            foreach (var session in sessionRegistry.GetSessions())
            {
                using (await session.AcquirePacketLockAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    var now = clock.GetCurrentInstant();

                    var items = session.Character.StaticBonusList
                        .Where(s => s.DateEnd == null || s.DateEnd > now)
                        .Select(s => s.ItemVNum is { } vnum ? new UmiSubPacket
                        {
                            ItemVNum = vnum,
                            Time = s.DateEnd is { } end ? (int)Math.Ceiling((end - now).TotalHours) : -1
                        } : null)
                        .Where(i => i != null)
                        .ToList();
                    if (items.Count != 0)
                    {
                        await session.SendPacketAsync(new UmiPacket { Items = items });
                    }

                    foreach (var buff in buffService.GetActiveBuffs(session.Character)
                                 .Where(b => b.Static && b.ExpiresAt != Instant.MaxValue && b.ExpiresAt > now))
                    {
                        if (buff.ItemVNum is not { } vnum)
                        {
                            continue;
                        }

                        await session.SendPacketAsync(new SayiPacket
                        {
                            VisualType = VisualType.Player,
                            VisualId = session.Character.CharacterId,
                            Type = SayColorType.Red,
                            Message = Game18NConstString.RemainingTimeMinutes,
                            ArgumentType = 2,
                            Game18NArguments = { vnum.ToString(), (int)Math.Ceiling((buff.ExpiresAt - now).TotalMinutes) }
                        });
                    }
                }
            }
        }
    }
}
