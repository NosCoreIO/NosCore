//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class TitlePart(IDao<TitleDto, Guid> titleDao) : ICharacterPart
{
    public int Order => 300;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.Titles = await titleDao.Where(s => s.CharacterId == characterId).ToListAsync();
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        titleDao.TryInsertOrUpdateAsync(player.Titles).OrFailAsync("Title upsert");
}
