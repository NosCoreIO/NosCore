//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Parsers
{
    public class PetTrainerBeadParser(IDao<ItemDto, short> itemDao, ILogger<PetTrainerBeadParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertPetTrainerBeadsAsync();

        public async Task InsertPetTrainerBeadsAsync()
        {
            var beads = new List<ItemDto>();
            foreach (var item in (await itemDao.LoadAllAsync()))
            {
                if (PetTrainerBeads.All.Contains(item.VNum))
                {
                    item.HoldsOnlyTopStarPets = true;
                    beads.Add(item);
                }
            }

            await itemDao.TryInsertOrUpdateAsync(beads).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.PET_TRAINER_BEADS_PARSED], beads.Count);
        }
    }
}
