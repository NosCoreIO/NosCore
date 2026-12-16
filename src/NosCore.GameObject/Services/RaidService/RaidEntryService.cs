//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.RaidService
{
    public class RaidEntryService(IDao<RaidEntryDto, Guid> raidEntryDao, IClock clock, ILogger<RaidEntryService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IRaidEntryService
    {
        public int Remaining(long characterId, short raidId, byte perDay) =>
            Math.Max(0, perDay - UsedToday(Find(characterId, raidId), clock.GetCurrentInstant()));

        public async Task UseAsync(long characterId, short raidId)
        {
            var now = clock.GetCurrentInstant();
            var entry = Find(characterId, raidId) ?? new RaidEntryDto { Id = Guid.NewGuid(), CharacterId = characterId, RaidId = raidId };
            entry.Used = (byte)Math.Min(byte.MaxValue, UsedToday(entry, now) + 1);
            entry.UsedAt = now;
            if (await raidEntryDao.TryInsertOrUpdateAsync(entry) == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.RAID_ENTRY_NOT_SAVED], characterId, raidId);
            }
        }

        private RaidEntryDto? Find(long characterId, short raidId) =>
            raidEntryDao.Where(e => e.CharacterId == characterId && e.RaidId == raidId)?.FirstOrDefault();

        private static int UsedToday(RaidEntryDto? entry, Instant now) =>
            entry != null && entry.UsedAt >= MinilandPointExtensions.LastDailyReset(now) ? entry.Used : 0;
    }
}
