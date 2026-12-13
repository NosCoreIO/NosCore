//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ShopService
{
    [TestClass]
    public class ShopPacketsTests
    {
        private const short PotionVNum = 1;
        private const short SwordVNum = 2;

        [TestMethod]
        public async Task TheShelfListsOnlyFilledSlotsInSlotOrder()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var items = world.CreateItemGenerator(new List<ItemDto>
            {
                new Item { Type = NoscorePocketType.Etc, VNum = PotionVNum, Price = 50 },
                new Item { Type = NoscorePocketType.Equipment, VNum = SwordVNum, Price = 900 }
            });
            var shop = new Shop { Size = 10 };
            shop.ShopItems[0] = new ShopItem { Slot = 5, Type = 0, ItemInstance = items.Create(SwordVNum) };
            shop.ShopItems[1] = new ShopItem { Slot = 2, Type = 0, ItemInstance = items.Create(PotionVNum) };

            var shelf = session.Character.GenerateNInv(shop, 1, 0);

            PacketAssert.AreEqual(new List<NInvItemSubPacket?>
            {
                new() { Type = PocketType.Etc, Slot = 2, VNum = PotionVNum, RareAmount = null, Price = 50 },
                new() { Type = PocketType.Equipment, Slot = 5, VNum = SwordVNum, RareAmount = 0, UpgradeDesign = 0, Price = 900 }
            }, shelf.Items);
        }
    }
}
