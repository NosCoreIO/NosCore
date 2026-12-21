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

public class RespawnPart(IDao<RespawnDto, long> respawnDao) : ICharacterPart
{
    public int Order => 400;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.Respawns = await respawnDao.Where(s => s.CharacterId == characterId).ToListAsync();
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        respawnDao.TryInsertOrUpdateAsync(player.Respawns).OrFailAsync("Respawn upsert");
}
