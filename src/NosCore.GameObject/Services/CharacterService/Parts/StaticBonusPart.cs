//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class StaticBonusPart(IDao<StaticBonusDto, long> staticBonusDao) : ICharacterPart
{
    public int Order => 200;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.StaticBonusList = await staticBonusDao.Where(s => s.CharacterId == characterId).ToListAsync();
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var bonuses = player.StaticBonusList;
        var toDelete = (await staticBonusDao.Where(i => i.CharacterId == characterId).ToListAsync())
            .Where(i => bonuses.All(o => o.StaticBonusId != i.StaticBonusId)).Select(s => s.StaticBonusId).ToList();
        await staticBonusDao.TryDeleteAsync(toDelete).OrFailAsync("StaticBonus delete");
        await staticBonusDao.TryInsertOrUpdateAsync(bonuses).OrFailAsync("StaticBonus upsert");
    }
}
