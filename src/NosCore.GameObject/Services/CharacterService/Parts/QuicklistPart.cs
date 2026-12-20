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

public class QuicklistPart(IDao<QuicklistEntryDto, Guid> quicklistEntryDao) : ICharacterPart
{
    public int Order => 100;

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.QuicklistEntries = quicklistEntryDao
            .Where(s => s.CharacterId == characterId)?.ToList() ?? new List<QuicklistEntryDto>();
        return Task.CompletedTask;
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var entries = player.QuicklistEntries;
        var toDelete = (quicklistEntryDao.Where(i => i.CharacterId == characterId) ?? [])
            .Where(i => entries.All(o => o.Id != i.Id)).Select(s => s.Id).ToArray();
        await quicklistEntryDao.TryDeleteAsync(toDelete).OrFailAsync("QuicklistEntry delete");
        await quicklistEntryDao.TryInsertOrUpdateAsync(entries).OrFailAsync("QuicklistEntry upsert");
    }
}
