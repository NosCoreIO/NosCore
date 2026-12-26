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
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class StartRankingMonthHandler(IClock clock, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public Task Handle(StartRankingMonthMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                var character = session.Character;
                if (!character.StartRankingMonthIfDue(now))
                {
                    return;
                }

                await session.SendPacketAsync(character.GenerateScr());
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PopularityRankingsReset));
                await character.MapInstance.SendPacketAsync(new ServerComplPacket { VisualId = character.CharacterId, Compliment = 0 });
            });
        }
    }
}
