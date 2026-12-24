//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RemoveTimeoutStaticBonusesHandler(IInventoryService inventoryService,
        IClock clock,
        ISessionRegistry sessionRegistry)
    {
        public static readonly Duration Period = Duration.FromMinutes(1);

        [UsedImplicitly]
        public Task Handle(RemoveTimeoutStaticBonusesMessage _)
        {
            var now = clock.GetCurrentInstant();
            return sessionRegistry.ForEachPlayerAsync(async session =>
            {
                var character = session.Character;
                await session.SendPacketsAsync(character.GenerateLastHoursWarnings(now, Period));
                var expired = character.StaticBonusList.Where(s => s.DateEnd != null && s.DateEnd < now).ToList();
                if (expired.Count == 0)
                {
                    return;
                }

                character.StaticBonusList.RemoveAll(expired.Contains);
                foreach (var bonus in expired)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, bonus.StaticBonusType switch
                    {
                        StaticBonusType.MedalOfErenia => Game18NConstString.MedalEreniaExpired,
                        StaticBonusType.AdventurersMedal => Game18NConstString.AdventurerMedalExpired,
                        _ => Game18NConstString.MagicItemExpired,
                    }));
                }

                await session.SendPacketAsync(character.GenerateExts(inventoryService));
            });
        }
    }
}
