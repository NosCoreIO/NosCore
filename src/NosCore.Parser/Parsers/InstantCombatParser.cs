//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Parsers
{
    public class InstantCombatParser(IDao<InstantCombatMonsterDto, short> monsterDao,
        IDao<InstantCombatDropDto, short> dropDao, IDao<InstantCombatPrizeRequirementDto, short> prizeDao,
        ILogger<InstantCombatParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertInstantCombatWavesAsync();

        public async Task InsertInstantCombatWavesAsync()
        {
            var monsters = InstantCombatWaves.Monsters.Select((m, i) => new InstantCombatMonsterDto
            {
                InstantCombatMonsterId = (short)(i + 1),
                LevelMinimum = m.LevelMinimum,
                Wave = m.Wave,
                NpcMonsterVNum = m.NpcMonsterVNum,
                Amount = m.Amount,
                IsMoving = m.IsMoving,
            }).ToList();
            var drops = InstantCombatWaves.Drops.Select((d, i) => new InstantCombatDropDto
            {
                InstantCombatDropId = (short)(i + 1),
                LevelMinimum = d.LevelMinimum,
                Wave = d.Wave,
                ItemVNum = d.ItemVNum,
                Amount = d.Amount,
                Chance = d.Chance,
            }).ToList();
            var prizes = InstantCombatWaves.PrizeRequirements.Select((p, i) => new InstantCombatPrizeRequirementDto
            {
                InstantCombatPrizeRequirementId = (short)(i + 1),
                LevelMinimum = p.LevelMinimum,
                Wave = p.Wave,
                RequiredDamage = p.RequiredDamage,
                Gold = p.Gold,
            }).ToList();

            await monsterDao.TryDeleteAsync((await monsterDao.LoadAllAsync()).Select(m => m.InstantCombatMonsterId).ToList()).OrThrowAsync();
            await dropDao.TryDeleteAsync((await dropDao.LoadAllAsync()).Select(d => d.InstantCombatDropId).ToList()).OrThrowAsync();
            await prizeDao.TryDeleteAsync((await prizeDao.LoadAllAsync()).Select(p => p.InstantCombatPrizeRequirementId).ToList()).OrThrowAsync();
            await monsterDao.TryInsertOrUpdateAsync(monsters).OrThrowAsync();
            await dropDao.TryInsertOrUpdateAsync(drops).OrThrowAsync();
            await prizeDao.TryInsertOrUpdateAsync(prizes).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.INSTANT_COMBAT_PARSED], monsters.Count, drops.Count, prizes.Count);
        }
    }
}
