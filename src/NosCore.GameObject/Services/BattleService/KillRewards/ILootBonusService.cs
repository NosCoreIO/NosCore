//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public interface ILootBonusService
{
    (int Double, int None) DropChances(PlayerComponentBundle player);

    // What the player's gold bonuses add on top of that much gold.
    long GoldBonus(PlayerComponentBundle player, long amount);
}
