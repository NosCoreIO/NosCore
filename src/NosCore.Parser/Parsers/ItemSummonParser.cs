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
    public class ItemSummonParser(IDao<ItemDto, short> itemDao, IDao<NpcMonsterDto, short> npcMonsterDao,
        IDao<ItemSummonDto, int> itemSummonDao, ILogger<ItemSummonParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertItemSummonsAsync();

        public async Task InsertItemSummonsAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            var monsters = (await npcMonsterDao.LoadAllAsync()).Select(m => m.NpcMonsterVNum).ToHashSet();
            var id = 1;
            var rows = ItemSummons.All
                .Where(s => items.Contains(s.Key))
                .SelectMany(s => s.Value.Where(monsters.Contains).Select(monster => new ItemSummonDto
                {
                    ItemSummonId = id++,
                    ItemVNum = s.Key,
                    NpcMonsterVNum = monster,
                }))
                .ToList();

            await NumberedRows.ReplaceAsync(itemSummonDao, rows, r => r.ItemSummonId);
            logger.LogInformation(logLanguage[LogLanguageKey.ITEM_SUMMONS_PARSED], rows.Count, rows.Select(r => r.ItemVNum).Distinct().Count());
        }
    }
}
