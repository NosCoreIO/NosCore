//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class ResetGlacernonSeasonHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(ResetGlacernonSeasonMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                bool cleared;
                using (await session.AcquirePacketLockAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    cleared = session.Character.CharacterDto.ResetAct4IfDue(now);
                }

                if (cleared)
                {
                    await session.SendPacketAsync(new MsgiPacket
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.ContributionAndBattleStatsReset,
                    });
                }
            }
        }
    }
}
