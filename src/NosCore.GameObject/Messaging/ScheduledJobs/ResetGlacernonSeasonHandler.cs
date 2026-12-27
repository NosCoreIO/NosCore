//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs.Extensions;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class ResetGlacernonSeasonHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public Task Handle(ResetGlacernonSeasonMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                if (session.Character.ResetAct4IfDue(now))
                {
                    await session.SendPacketAsync(session.Character.GenerateScr());
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ContributionAndBattleStatsReset));
                }
            });
        }
    }
}
