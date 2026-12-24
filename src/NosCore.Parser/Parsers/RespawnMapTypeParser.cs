//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class RespawnMapTypeParser(IDao<RespawnMapTypeDto, RespawnType> respawnMapTypeDao, ILogger<RespawnMapTypeParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertRespawnMapTypeAsync();

        public async Task InsertRespawnMapTypeAsync()
        {
            var respawnmaptypemaps = new List<RespawnMapTypeDto>
            {
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultAct1,
                    MapId = 1,
                    DefaultX = 80,
                    DefaultY = 116,
                    Name = "Default"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.ReturnAct1,
                    MapId = 0,
                    DefaultX = 0,
                    DefaultY = 0,
                    Name = "Return"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultAct5,
                    MapId = 170,
                    DefaultX = 88,
                    DefaultY = 60,
                    Name = "DefaultAct5"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.ReturnAct5,
                    MapId = 0,
                    DefaultX = 0,
                    DefaultY = 0,
                    Name = "ReturnAct5"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultAct6,
                    MapId = 228,
                    DefaultX = 72,
                    DefaultY = 102,
                    Name = "DefaultAct6"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultAct62,
                    MapId = 228,
                    DefaultX = 72,
                    DefaultY = 102,
                    Name = "DefaultAct62"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultOasis,
                    MapId = 261,
                    DefaultX = 66,
                    DefaultY = 70,
                    Name = "DefaultOasis"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.Act4Angel,
                    MapId = 130,
                    DefaultX = 39,
                    DefaultY = 42,
                    Name = "Act4Angel"
                },
                new()
                {
                    RespawnMapTypeId = RespawnType.Act4Demon,
                    MapId = 131,
                    DefaultX = 39,
                    DefaultY = 42,
                    Name = "Act4Demon"
                },
                // Where a player who never set a place in Dragonveil revives is unknown, so that stays the Act 1 place.
                new()
                {
                    RespawnMapTypeId = RespawnType.DefaultAct8,
                    MapId = 1,
                    DefaultX = 80,
                    DefaultY = 116,
                    Name = "DefaultAct8"
                }
            };
            await respawnMapTypeDao.TryInsertOrUpdateAsync(respawnmaptypemaps).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.RESPAWNTYPE_PARSED],
                respawnmaptypemaps.Count());
        }
    }
}
