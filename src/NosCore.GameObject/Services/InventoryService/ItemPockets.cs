//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.InventoryService;

public static class ItemPockets
{
    // Where an item lands when nothing names a pocket for it.
    public static NoscorePocketType BagPocket(this ItemDto item) => item.IsRaidItem ? NoscorePocketType.Raid : item.Type;

    public static bool HoldsStacks(this NoscorePocketType pocket) =>
        pocket is NoscorePocketType.Main or NoscorePocketType.Etc or NoscorePocketType.Raid;
}
