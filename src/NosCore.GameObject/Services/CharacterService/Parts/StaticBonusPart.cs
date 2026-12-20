//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.StaticBonusList = staticBonusDao
            .Where(s => s.CharacterId == characterId)?.ToList() ?? new List<StaticBonusDto>();
        return Task.CompletedTask;
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var bonuses = player.StaticBonusList;
        var toDelete = (staticBonusDao.Where(i => i.CharacterId == characterId) ?? [])
            .Where(i => bonuses.All(o => o.StaticBonusId != i.StaticBonusId)).Select(s => s.StaticBonusId).ToList();
        await staticBonusDao.TryDeleteAsync(toDelete).OrFailAsync("StaticBonus delete");
        await staticBonusDao.TryInsertOrUpdateAsync(bonuses).OrFailAsync("StaticBonus upsert");
    }
}
