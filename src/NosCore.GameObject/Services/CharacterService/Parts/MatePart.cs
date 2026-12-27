//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class MatePart(IMateService mateService, ICardCatalog cardCatalog) : ICharacterPart
{
    public int Order => 700;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        foreach (var mate in await mateService.LoadAsync(player.CharacterId))
        {
            // The saved HP and MP are only held to the maxima once the worn gear, loaded before, counts in them.
            mate.TakeGearEffects(player.Inventory, cardCatalog);
            player.Mates[mate.MateTransportId] = mate;
        }
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        mateService.SaveAsync(player.CharacterId, player.Mates.Values).OrFailAsync("Mate save");
}
