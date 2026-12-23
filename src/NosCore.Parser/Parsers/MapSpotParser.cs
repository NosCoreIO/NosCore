//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class MapSpotParser(IDao<MapDto, short> mapDao, IDao<MapSpotDto, MapSpotType> mapSpotDao,
        ILogger<MapSpotParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertMapSpotsAsync();

        public async Task InsertMapSpotsAsync()
        {
            var maps = (await mapDao.LoadAllAsync()).Select(m => m.MapId).ToHashSet();
            var rows = MapSpots.All
                .Where(s => maps.Contains(s.Value.MapId))
                .Select(s => new MapSpotDto
                {
                    MapSpotType = s.Key,
                    MapId = s.Value.MapId,
                    MapX = s.Value.X,
                    MapY = s.Value.Y,
                    Size = s.Value.Size,
                })
                .ToList();

            await mapSpotDao.TryInsertOrUpdateAsync(rows).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.MAP_SPOTS_PARSED], rows.Count);
        }
    }
}
