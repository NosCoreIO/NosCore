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

public class RespawnPart(IDao<RespawnDto, long> respawnDao) : ICharacterPart
{
    public int Order => 400;

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.Respawns = respawnDao.Where(s => s.CharacterId == characterId)?.ToList() ?? new List<RespawnDto>();
        return Task.CompletedTask;
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        respawnDao.TryInsertOrUpdateAsync(player.Respawns).OrFailAsync("Respawn upsert");
}
