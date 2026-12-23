//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

// One kind of loot a monster leaves, run in Order once the kill is known to drop loot at all.
public interface IKillLoot
{
    int Order { get; }

    Task DropAsync(MonsterKill kill, KillLoot loot);
}
