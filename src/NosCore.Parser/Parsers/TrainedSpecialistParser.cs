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
    public class TrainedSpecialistParser(IDao<ItemDto, short> itemDao, IDao<TrainedSpecialistDto, short> trainedSpecialistDao,
        ILogger<TrainedSpecialistParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertTrainedSpecialistsAsync();

        public async Task InsertTrainedSpecialistsAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            var cards = TrainedSpecialists.All.Where(c => items.Contains(c.ItemVNum)).ToList();
            await trainedSpecialistDao.TryInsertOrUpdateAsync(cards).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.TRAINED_SPECIALISTS_PARSED], cards.Count);
        }
    }
}
