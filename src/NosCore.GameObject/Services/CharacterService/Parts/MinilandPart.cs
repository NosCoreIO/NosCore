//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.MinilandService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class MinilandPart(IMinilandService minilandService) : ICharacterPart
{
    public int Order => 800;

    // The miniland is opened by the miniland service, not with the character.
    public Task LoadAsync(PlayerComponentBundle player) => Task.CompletedTask;

    public Task SaveAsync(PlayerComponentBundle player) => minilandService.SaveAsync(player.CharacterId);
}
