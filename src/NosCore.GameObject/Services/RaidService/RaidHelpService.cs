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
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.RaidService
{
    public class RaidHelpService(IDao<RaidHelpDto, Guid> raidHelpDao, IClock clock, ILogger<RaidHelpService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IRaidHelpService
    {
        public async Task<bool> TryRecordAsync(long characterId, short raidId)
        {
            var now = clock.GetCurrentInstant();
            var help = raidHelpDao.Where(h => h.CharacterId == characterId && h.RaidId == raidId)?.FirstOrDefault();
            if (help != null && help.HelpedAt.InUtc().Date == now.InUtc().Date)
            {
                return false;
            }

            help ??= new RaidHelpDto { Id = Guid.NewGuid(), CharacterId = characterId, RaidId = raidId };
            help.HelpedAt = now;
            if (await raidHelpDao.TryInsertOrUpdateAsync(help) == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.RAID_HELP_SAVE_FAILED], characterId, raidId);
            }

            return true;
        }
    }
}
