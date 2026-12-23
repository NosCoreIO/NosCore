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
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class CompletedTimeSpacePart(IDao<CompletedTimeSpaceDto, Guid> completedTimeSpaceDao) : ICharacterPart
{
    public int Order => 500;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.CompletedTimeSpaces = (await completedTimeSpaceDao.Where(s => s.CharacterId == characterId).ToListAsync())
            .Select(s => s.TimeSpaceId).ToImmutableHashSet();
    }

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        var completed = player.CompletedTimeSpaces ?? [];
        var stored = (await completedTimeSpaceDao.Where(s => s.CharacterId == characterId).ToListAsync())
            .Select(s => s.TimeSpaceId);
        var added = completed.Except(stored)
            .Select(id => new CompletedTimeSpaceDto { Id = Guid.NewGuid(), CharacterId = characterId, TimeSpaceId = id })
            .ToList();
        if (added.Count > 0)
        {
            await completedTimeSpaceDao.TryInsertOrUpdateAsync(added).OrFailAsync("CompletedTimeSpace insert");
        }
    }
}
