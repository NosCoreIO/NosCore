//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

// A save that stores a bazaar operation's channel side records it too, so a channel that stops before
// settling leaves the master enough to settle it rather than compensate it.
public class AppliedBazaarOperationPart(IDao<AppliedBazaarOperationDto, Guid> appliedBazaarOperationDao) : ICharacterPart
{
    public int Order => 1000;

    public Task LoadAsync(PlayerComponentBundle player) => Task.CompletedTask;

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        foreach (var operationId in player.AppliedBazaarOperations ?? [])
        {
            await appliedBazaarOperationDao.TryInsertOrUpdateAsync(new AppliedBazaarOperationDto
            {
                BazaarOperationId = operationId,
                CharacterId = player.CharacterId
            }).OrFailAsync("Applied bazaar operation upsert");
        }
    }
}
