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
    public class CostumeMorphParser(IDao<ItemDto, short> itemDao, IDao<NpcMonsterDto, short> npcMonsterDao,
        IDao<CostumeMorphDto, int> costumeMorphDao, ILogger<CostumeMorphParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertCostumeMorphsAsync();

        // The client draws a player morph of 1000000 + a monster vnum as that monster: packet traces show
        // Halloween scroll users as c_mode/in morphs 1000404, 1000405, 1000446 and 1000249.
        private const int MonsterMorphOffset = 1_000_000;

        public async Task InsertCostumeMorphsAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            var monsters = (await npcMonsterDao.LoadAllAsync()).Select(m => m.NpcMonsterVNum).ToHashSet();
            var id = 1;
            var rows = CostumeScrolls.All
                .Where(s => items.Contains(s.Key))
                .SelectMany(s => s.Value.Where(monsters.Contains).Select(monster => new CostumeMorphDto
                {
                    CostumeMorphId = id++,
                    ItemVNum = s.Key,
                    Morph = MonsterMorphOffset + monster,
                }))
                .ToList();

            await NumberedRows.ReplaceAsync(costumeMorphDao, rows, r => r.CostumeMorphId);
            logger.LogInformation(logLanguage[LogLanguageKey.COSTUME_MORPHS_PARSED], rows.Count, rows.Select(r => r.ItemVNum).Distinct().Count());
        }
    }
}
