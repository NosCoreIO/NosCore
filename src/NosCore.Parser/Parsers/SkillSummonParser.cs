//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class SkillSummonParser(IDao<SkillDto, short> skillDao, IDao<NpcMonsterDto, short> npcMonsterDao,
        IDao<SkillSummonDto, int> skillSummonDao, ILogger<SkillSummonParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertSkillSummonsAsync();

        public async Task InsertSkillSummonsAsync()
        {
            var skills = (await skillDao.LoadAllAsync()).Select(s => s.SkillVNum).ToHashSet();
            var monsters = (await npcMonsterDao.LoadAllAsync()).Select(m => m.NpcMonsterVNum).ToHashSet();
            var id = 1;
            var rows = SkillSummons.All
                .Where(s => skills.Contains(s.Key))
                .SelectMany(s => s.Value.Where(m => monsters.Contains(m.Monster)).Select(m => new SkillSummonDto
                {
                    SkillSummonId = id++,
                    SkillVNum = s.Key,
                    NpcMonsterVNum = m.Monster,
                    Weight = m.Weight,
                }))
                .ToList();

            await NumberedRows.ReplaceAsync(skillSummonDao, rows, r => r.SkillSummonId);
            logger.LogInformation(logLanguage[LogLanguageKey.SKILL_SUMMONS_PARSED], rows.Count, rows.Select(r => r.SkillVNum).Distinct().Count());
        }
    }
}
