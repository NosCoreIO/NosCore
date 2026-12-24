//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.FishingService;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class CaughtFishPart(IDao<CharacterFishDto, Guid> characterFishDao, IFishingCatalog catalog) : ICharacterPart
{
    public int Order => 510;

    public async Task LoadAsync(PlayerComponentBundle player) =>
        player.CaughtFish = (
            from row in await StoredAsync(player.CharacterId)
            let fish = catalog.GetFish(row.FishItemVNum)
            where fish != null
            select (fish, row)).ToImmutableDictionary(caught => caught.fish.ItemVNum,
                caught => new CaughtFish(caught.fish.LogIndex, caught.row.Amount, caught.row.BiggestSize));

    public async Task SaveAsync(PlayerComponentBundle player)
    {
        if (player.CaughtFish is not { Count: > 0 } caught)
        {
            return;
        }

        var stored = (await StoredAsync(player.CharacterId)).ToDictionary(row => row.FishItemVNum);
        var changed = new List<CharacterFishDto>();
        foreach (var (vNum, fish) in caught)
        {
            var row = stored.GetValueOrDefault(vNum) ?? new CharacterFishDto { Id = Guid.NewGuid(), CharacterId = player.CharacterId, FishItemVNum = vNum };
            if (row.Amount == fish.Amount && row.BiggestSize == fish.BiggestSize)
            {
                continue;
            }

            row.Amount = fish.Amount;
            row.BiggestSize = fish.BiggestSize;
            changed.Add(row);
        }

        if (changed.Count > 0)
        {
            await characterFishDao.TryInsertOrUpdateAsync(changed).OrFailAsync("CharacterFish update");
        }
    }

    private Task<List<CharacterFishDto>> StoredAsync(long characterId) =>
        characterFishDao.Where(row => row.CharacterId == characterId).ToListAsync();
}
