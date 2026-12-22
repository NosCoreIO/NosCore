//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.SkillService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

// Skills are written when they are learned or forgotten, so a save has nothing left to write.
public class SkillPart(ISkillService skillService) : ICharacterPart
{
    public int Order => -50;

    public Task LoadAsync(PlayerComponentBundle player) => skillService.LoadSkill(player);

    public Task SaveAsync(PlayerComponentBundle player) => Task.CompletedTask;
}
