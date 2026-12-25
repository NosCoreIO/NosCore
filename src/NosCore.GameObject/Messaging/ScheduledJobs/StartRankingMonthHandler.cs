//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class StartRankingMonthHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(StartRankingMonthMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                bool cleared;
                using (await session.PacketLock.AcquireAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    cleared = session.Character.StartRankingMonthIfDue(now);
                }

                if (cleared)
                {
                    await session.SendPacketAsync(session.Character.GenerateScr());
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PopularityRankingsReset));
                }
            }
        }
    }
}
