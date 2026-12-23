//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

// Owner is the player the loot is reserved for; DoubleChance is their percent chance of a drop coming twice.
public sealed record KillLoot(PlayerComponentBundle? Owner, int DoubleChance);
