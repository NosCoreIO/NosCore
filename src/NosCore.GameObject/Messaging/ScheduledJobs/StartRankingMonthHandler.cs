//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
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
        public async Task Handle(StartRankingMonthMessage _)
        {
            var now = clock.GetCurrentInstant();
            foreach (var session in sessionRegistry.GetSessions())
            {
                ScrPacket? cleared;
                PlayerComponentBundle character;
                using (await session.PacketLock.AcquireAsync())
                {
                    if (!session.HasPlayerEntity)
                    {
                        continue;
                    }

                    character = session.Character;
                    cleared = character.StartRankingMonthIfDue(now) ? character.GenerateScr() : null;
                }

                if (cleared != null)
                {
                    await session.SendPacketAsync(cleared);
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PopularityRankingsReset));
                    await character.MapInstance.SendPacketAsync(new ServerComplPacket { VisualId = character.CharacterId, Compliment = 0 });
                }
            }
        }
    }
}
