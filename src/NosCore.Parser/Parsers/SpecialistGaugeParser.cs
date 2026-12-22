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
    public class SpecialistGaugeParser(IDao<ItemDto, short> itemDao, IDao<CardDto, short> cardDao, IDao<SpecialistGaugeDto, short> gaugeDao,
        IDao<SpecialistGaugeTierDto, int> tierDao, ILogger<SpecialistGaugeParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertSpecialistGaugesAsync();

        public async Task InsertSpecialistGaugesAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            var cards = (await cardDao.LoadAllAsync()).Select(c => c.CardId).ToHashSet();
            var known = SpecialistGauges.All.Where(g => items.Contains(g.Key)).ToList();
            var gauges = known.Select(g => new SpecialistGaugeDto { ItemVNum = g.Key, Type = g.Value.Type, Maximum = g.Value.Maximum }).ToList();
            var id = 1;
            var tiers = known
                .SelectMany(g => g.Value.Tiers.Where(t => cards.Contains(t.Card)).Select(t => new SpecialistGaugeTierDto
                {
                    SpecialistGaugeTierId = id++,
                    ItemVNum = g.Key,
                    Side = t.Side,
                    Points = t.Points,
                    CardId = t.Card,
                }))
                .ToList();

            await gaugeDao.TryInsertOrUpdateAsync(gauges).OrThrowAsync();
            await NumberedRows.ReplaceAsync(tierDao, tiers, t => t.SpecialistGaugeTierId);
            logger.LogInformation(logLanguage[LogLanguageKey.SPECIALIST_GAUGES_PARSED], gauges.Count, tiers.Count);
        }
    }
}
