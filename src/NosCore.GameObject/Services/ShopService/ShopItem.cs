//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ShopService
{
    public class ShopItem : ShopItemDto
    {
        public required IItemInstance ItemInstance { get; set; }

        public long? Price { get; set; }

        public short? Amount { get; set; }

        // Rounded down for one piece: the client multiplies the price it was shown by the amount.
        public long GetUnitPrice(double priceMultiplier) => Price ?? (long)(ItemInstance.Item.Price * priceMultiplier);
    }
}
