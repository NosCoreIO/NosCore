//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public class StaticBuffPart(IStaticBuffService staticBuffService) : ICharacterPart
{
    public int Order => 600;

    public Task LoadAsync(PlayerComponentBundle player)
    {
        staticBuffService.Load(player);
        return Task.CompletedTask;
    }

    public Task SaveAsync(PlayerComponentBundle player) =>
        staticBuffService.SaveAsync(player).OrFailAsync("StaticBuff save");
}
