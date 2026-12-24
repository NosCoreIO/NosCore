//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using System.Linq;

namespace NosCore.GameObject.Services.UpgradeService;

public static class ItemOpenedUpgrades
{
    // The bag can hold several items that open the same window: the one that opened it is spent first.
    public static ItemDto? OpeningItem(this IItemOpenedUpgradeOperation operation, PlayerComponentBundle player)
    {
        var opener = player.NpcDialog?.OpenedBy;
        return player.Inventory.Values.Select(i => i.ItemInstance.Item).Where(operation.IsOpenedBy)
            .OrderByDescending(i => i.VNum == opener?.VNum).ThenBy(i => i.VNum).FirstOrDefault();
    }
}
