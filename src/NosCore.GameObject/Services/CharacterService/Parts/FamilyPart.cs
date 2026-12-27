//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.FamilyService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class FamilyPart(IFamilyService familyService) : ICharacterPart
{
    public int Order => 650;

    public async Task LoadAsync(PlayerComponentBundle player)
    {
        player.SetFamily(await familyService.GetFamilyAsync(player.CharacterId));
        if (player.FamilyFactionToFollow(joined: false) is { } faction)
        {
            player.SetFaction(faction);
        }
    }

    // Membership is written by the family service as it changes.
    public Task SaveAsync(PlayerComponentBundle player) => Task.CompletedTask;
}
