//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class ServicePriceParser(IDao<ServicePriceDto, ServicePriceType> servicePriceDao,
        ILogger<ServicePriceParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertServicePricesAsync();

        public async Task InsertServicePricesAsync()
        {
            var rows = ServicePrices.All
                .Select(s => new ServicePriceDto
                {
                    ServicePriceType = s.Key,
                    Gold = s.Value.Gold,
                    SeedsOfPower = s.Value.SeedsOfPower,
                })
                .ToList();

            await servicePriceDao.TryInsertOrUpdateAsync(rows).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.SERVICE_PRICES_PARSED], rows.Count);
        }
    }
}
