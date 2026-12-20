//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public interface IQuestGoldService
{
    long Roll(byte monsterLevel, int monsters);

    // Returns what was actually paid once the gold cap is applied.
    Task<long> PayAsync(PlayerComponentBundle character, long amount);
}
