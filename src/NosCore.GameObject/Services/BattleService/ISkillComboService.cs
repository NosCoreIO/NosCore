//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public interface ISkillComboService
{
    // Counts this use of the skill and gives the blow its streak has reached, if a combo row changes it.
    SkillInfo? Advance(PlayerComponentBundle player, SkillInfo skill);

    // A blow that misses ends the streak: the next one is the first again.
    void Break(PlayerComponentBundle player);
}
