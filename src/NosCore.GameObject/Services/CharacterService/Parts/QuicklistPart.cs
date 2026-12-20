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

public class QuicklistPart(IDao<QuicklistEntryDto, Guid> quicklistEntryDao) : ICharacterPart
{
    public int Order => 100;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.QuicklistEntries = await quicklistEntryDao.Where(s => s.CharacterId == characterId).ToListAsync();
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var entries = player.QuicklistEntries;
        var toDelete = (await quicklistEntryDao.Where(i => i.CharacterId == characterId).ToListAsync())
            .Where(i => entries.All(o => o.Id != i.Id)).Select(s => s.Id).ToArray();
        await quicklistEntryDao.TryDeleteAsync(toDelete).OrFailAsync("QuicklistEntry delete");
        await quicklistEntryDao.TryInsertOrUpdateAsync(entries).OrFailAsync("QuicklistEntry upsert");
    }
}
