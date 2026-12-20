//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.InventoryService
{
    // An inventory with the bonuses that widen its pockets: a player converts to one, and an inventory
    // built before its character exists is given its bonuses explicitly.
    public readonly record struct InventoryHolder(Inventory Inventory, IEnumerable<StaticBonusDto> StaticBonuses)
    {
        public static implicit operator InventoryHolder(PlayerComponentBundle player) =>
            new(player.Inventory, player.StaticBonusList);
    }
}
