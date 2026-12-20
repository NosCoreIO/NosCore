//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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

    public Task LoadAsync(PlayerComponentBundle player)
    {
        var characterId = player.CharacterId;
        player.CompletedTimeSpaces = completedTimeSpaceDao
            .Where(s => s.CharacterId == characterId)?.Select(s => s.TimeSpaceId).ToImmutableHashSet();
        return Task.CompletedTask;
    }

    // Each completion is stored when the time-space is won.
    public Task SaveAsync(PlayerComponentBundle player) => Task.CompletedTask;
}
