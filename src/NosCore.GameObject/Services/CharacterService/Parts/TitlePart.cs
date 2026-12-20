//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.Titles = titleDao.Where(s => s.CharacterId == characterId)?.ToList() ?? new List<TitleDto>();
        return Task.CompletedTask;
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        titleDao.TryInsertOrUpdateAsync(player.Titles).OrFailAsync("Title upsert");
}
