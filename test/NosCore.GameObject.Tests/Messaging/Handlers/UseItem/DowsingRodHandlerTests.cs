//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class DowsingRodHandlerTests
    {
        [TestMethod]
        [DataRow(MapInstanceType.NormalInstance, true)]
        [DataRow(MapInstanceType.BaseMapInstance, false)]
        public async Task OnlyASpecialMapTurnsTheRodAway(MapInstanceType map, bool told)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.Character.MapInstance.MapInstanceType = map;
            var rod = session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 2155, Type = NoscorePocketType.Main, ItemType = ItemType.Magical, Effect = ItemEffectType.DowsingRod,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);

            await world.Create<DowsingRodHandler>().HandleRoutedAsync(ItemUse.By(session, rod, mode: 0));

            Assert.AreEqual(told, session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.DowsingRodOnlyOrdinaryMap));
            Assert.AreEqual(1, session.Character.Inventory.CountItem(2155));
        }
    }
}
