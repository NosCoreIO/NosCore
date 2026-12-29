//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ShopItemParserTests
    {
        private readonly List<short> _catalog = [1012, 2024, 2082, 2083, 2084, 3002, 3069];
        private readonly ShopDto _shop = new() { ShopId = 14, MapNpcId = 1895, ShopType = 3 };
        private readonly MapNpcDto _merchant = new() { MapNpcId = 1895, VNum = 301 };
        private readonly List<ShopItemDto> _saved = [];
        private readonly List<ShopItemDto> _stored = [];
        private readonly List<int> _deleted = [];
        private readonly Mock<ILogger<ShopItemParser>> _logger = new();
        private ShopItemParser _parser;
        private short? _dialog;

        private int WarningCount => _logger.Invocations.Count(i => i.Arguments.Contains(LogLevel.Warning));

        [TestInitialize]
        public void Setup()
        {
            var shopDao = DaoMock.Create<ShopDto, int>();
            shopDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<ShopDto>
            {
                new() { ShopId = 12, MapNpcId = 1893 },
                new() { ShopId = 13, MapNpcId = 1894, ShopType = 36 },
                _shop
            });
            var mapNpcDao = DaoMock.Create<MapNpcDto, int>();
            mapNpcDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(() => [_merchant, new MapNpcDto { MapNpcId = 1894, VNum = 1364, Dialog = _dialog }]);
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(() => [
                .. _catalog.Select(vnum => new ItemDto { VNum = vnum }),
                new ItemDto { VNum = 21, ItemType = ItemType.Weapon },
                new ItemDto { VNum = 13, ItemType = ItemType.Armor },
                new ItemDto { VNum = 71, ItemType = ItemType.Fashion },
                new ItemDto { VNum = 2081, ItemType = ItemType.Ammo },
                new ItemDto { VNum = 1035, ItemType = ItemType.Production }
            ]);
            var shopItemDao = DaoMock.Create<ShopItemDto, int>();
            shopItemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(_stored);
            shopItemDao.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .Callback<IEnumerable<int>>(_deleted.AddRange)
                .ReturnsAsync(new List<ShopItemDto>());
            shopItemDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ShopItemDto>>()))
                .Callback<IEnumerable<ShopItemDto>>(_saved.AddRange)
                .ReturnsAsync(true);
            _parser = new ShopItemParser(shopItemDao.Object, shopDao.Object, mapNpcDao.Object, itemDao.Object, _logger.Object, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task AShopNeverOpenedSellsWhatItsDialogIsKnownToSell()
        {
            _dialog = 450;

            await _parser.InsertShopItemsAsync([]);

            CollectionAssert.AreEqual(new[] { (13, 12, 0, 2082), (13, 12, 1, 2083) },
                _saved.Select(s => (s.ShopId, (int)s.Type, (int)s.Slot, (int)s.ItemVNum)).ToList());
        }

        [TestMethod]
        public async Task AShopThatWasOpenedSellsOnlyWhatItShowed()
        {
            _dialog = 450;

            await _parser.InsertShopItemsAsync([
                Captured.Shopping(12, 1894),
                Captured.ItemShop(1894, new NInvItemSubPacket { Type = PocketType.Main, Slot = 0, VNum = 2084, Price = 300 })
            ]);

            Assert.AreEqual(2084, _saved.Single().ItemVNum);
        }

        [TestMethod]
        public async Task BothSignsGiveOneEntryPerShopWhenOnlyThePositiveItemExists()
        {
            var input = new ImportInput("", [
                Captured.ItemShop(1893,
                    new NInvItemSubPacket { Type = PocketType.Miniland, Slot = 0, VNum = -3002 },
                    new NInvItemSubPacket { Type = PocketType.Miniland, Slot = 1, VNum = 3069 }),
                Captured.ItemShop(1893, new NInvItemSubPacket { Type = PocketType.Miniland, Slot = 0, VNum = 3002 }),
                Captured.ItemShop(1894, new NInvItemSubPacket { Type = PocketType.Miniland, Slot = 0, VNum = -3002 })
            ]);

            await _parser.ImportAsync(input);

            CollectionAssert.AreEqual(new[] { (12, 0, 3002), (12, 1, 3069), (13, 0, 3002) },
                _saved.Select(s => (s.ShopId, (int)s.Slot, (int)s.ItemVNum)).ToList());
            Assert.AreEqual(0, WarningCount);
        }

        [TestMethod]
        public async Task AShopKeepsTheExactItemWhenTheCatalogDefinesANegativeNumber()
        {
            _catalog.AddRange([-3002, -3003, short.MinValue]);

            await _parser.InsertShopItemsAsync([
                Captured.ItemShop(1893,
                    new NInvItemSubPacket { VNum = -3002 },
                    new NInvItemSubPacket { Slot = 1, VNum = 3002 },
                    new NInvItemSubPacket { Slot = 2, VNum = -3003 },
                    new NInvItemSubPacket { Slot = 3, VNum = short.MinValue })
            ]);

            CollectionAssert.AreEqual(new short[] { -3002, 3002, -3003, short.MinValue },
                _saved.OrderBy(s => s.Slot).Select(s => s.ItemVNum).ToArray());
            Assert.AreEqual(0, WarningCount);
        }

        [TestMethod]
        public async Task UnknownItemsLeaveNoGapsInTheShop()
        {
            _stored.Add(new ShopItemDto { ShopItemId = 1, ShopId = 12, ItemVNum = 2084 });

            var input = new ImportInput("", [
                Captured.Npc(300, 1893, 10, 10),
                Captured.ItemShop(1893,
                    new NInvItemSubPacket { VNum = -9999 },
                    new NInvItemSubPacket { Slot = 1, VNum = short.MinValue },
                    new NInvItemSubPacket { Slot = 2, VNum = -3069 })
            ]);

            await Assert.ThrowsExactlyAsync<IncompleteShopStockException>(() => _parser.ImportAsync(input));

            var item = _saved.Single();
            Assert.AreEqual(3069, item.ItemVNum);
            Assert.AreEqual(0, item.Slot);
            CollectionAssert.AreEqual(new[] { 1 }, _deleted);
            Assert.AreEqual(1, WarningCount);
        }

        [TestMethod]
        public async Task AShopShowingOnlyUnknownItemsSellsNeitherOldNorDefaultStock()
        {
            _dialog = 450;
            _stored.Add(new ShopItemDto { ShopItemId = 1, ShopId = 13, ItemVNum = 2084 });

            var input = new ImportInput("", [
                Captured.Npc(1364, 1894, 10, 10),
                Captured.ItemShop(1894, new NInvItemSubPacket { VNum = 9999 })
            ]);

            await Assert.ThrowsExactlyAsync<IncompleteShopStockException>(() => _parser.ImportAsync(input));

            Assert.IsEmpty(_saved);
            CollectionAssert.AreEqual(new[] { 1 }, _deleted);
            Assert.AreEqual(1, WarningCount);
        }

        [TestMethod]
        public async Task TeomansPagesKeepTheirTabsWithoutTheClientRequests()
        {
            _stored.Add(new ShopItemDto { ShopItemId = 7, ShopId = 14, ItemVNum = 21, Slot = 1 });

            await _parser.InsertShopItemsAsync([
                Captured.ItemShop(1895, new NInvItemSubPacket { Slot = 3, VNum = 13 }),
                Captured.ItemShop(1895, new NInvItemSubPacket { Slot = 1, VNum = 21 }),
                Captured.ItemShop(1895,
                    new NInvItemSubPacket { Slot = 0, VNum = 2081, Type = PocketType.Etc },
                    new NInvItemSubPacket { Slot = 2, VNum = 1035, Type = PocketType.Main },
                    new NInvItemSubPacket { Slot = 4, VNum = 71 })
            ]);

            CollectionAssert.AreEqual(new[] { (12, 2081), (10, 21), (12, 1035), (11, 13), (12, 71) },
                _saved.OrderBy(s => s.Slot).Select(s => ((int)s.Type, (int)s.ItemVNum)).ToList());
            Assert.AreEqual(7, _saved.Single(s => s.ItemVNum == 21).ShopItemId);
        }

        [TestMethod]
        public async Task ARequestedTabAppliesOnlyToTheAnswerFromThatNpc()
        {
            await _parser.InsertShopItemsAsync([
                Captured.Shopping(12, 1894),
                Captured.ItemShop(1895, new NInvItemSubPacket { VNum = 21 }),
                Captured.Shopping(10, 1895),
                Captured.ItemShop(1895, new NInvItemSubPacket { Slot = 1, VNum = 71 }),
                Captured.ItemShop(1895, new NInvItemSubPacket { Slot = 2, VNum = 13 })
            ]);

            CollectionAssert.AreEqual(new byte[] { 10, 10, 11 }, _saved.OrderBy(s => s.Slot).Select(s => s.Type).ToList());
        }

        [TestMethod]
        public async Task ARequestedTabWinsOverAnEarlierPageWithoutItsRequest()
        {
            await _parser.InsertShopItemsAsync([
                Captured.ItemShop(1895, new NInvItemSubPacket { VNum = 21 }),
                Captured.Shopping(12, 1895),
                Captured.ItemShop(1895, new NInvItemSubPacket { VNum = 21 })
            ]);

            Assert.AreEqual(12, _saved.Single().Type);
        }

        [TestMethod]
        public async Task AnEarlierVisitOrASkillListDoesNotSetAnItemTab()
        {
            await _parser.InsertShopItemsAsync([
                Captured.Shopping(12, 1895),
                Captured.Arrival(1),
                Captured.ItemShop(1895, new NInvItemSubPacket { VNum = 21 }),
                Captured.Shopping(10, 1895),
                Captured.SkillShop(1895, 10, 220),
                Captured.ItemShop(1895, new NInvItemSubPacket { Slot = 1, VNum = 13 })
            ]);

            CollectionAssert.AreEqual(new byte[] { 10, 11 }, _saved.OrderBy(s => s.Slot).Select(s => s.Type).ToList());
        }

        [TestMethod]
        [DataRow(301, 4)]
        [DataRow(302, 3)]
        public async Task OtherShopsKeepTheirDefaultTabWithoutARequest(int npc, int shopType)
        {
            _merchant.VNum = (short)npc;
            _shop.ShopType = (byte)shopType;

            await _parser.InsertShopItemsAsync([Captured.ItemShop(1895, new NInvItemSubPacket { VNum = 21 })]);

            Assert.AreEqual(0, _saved.Single().Type);
        }

        [TestMethod]
        public async Task ItemsAreStoredUnderTheTabOpenedBeforeThem()
        {
            await _parser.InsertShopItemsAsync([
                Captured.Shopping(1, 1893),
                Captured.ItemShop(1893,
                    new NInvItemSubPacket { Type = PocketType.Equipment, Slot = 3, VNum = 1012, RareAmount = 7, UpgradeDesign = 5, Price = 10 },
                    new NInvItemSubPacket { Type = PocketType.Main, Slot = 5, VNum = 2024, RareAmount = 99, Price = 30 })
            ]);

            CollectionAssert.AreEqual(new[] { (1, 0, 1012, 7, 5), (1, 1, 2024, 0, 0) },
                _saved.Select(s => ((int)s.Type, (int)s.Slot, (int)s.ItemVNum, (int)s.Rare, (int)s.Upgrade)).ToList());
        }

        [TestMethod]
        public async Task AnEmptySlotIsSkipped()
        {
            await _parser.InsertShopItemsAsync([
                new NInvPacket
                {
                    VisualType = NosCore.Shared.Enumerations.VisualType.Npc,
                    VisualId = 1893,
                    ShopKind = 100,
                    Items = [null, new NInvItemSubPacket { Type = PocketType.Main, Slot = 1, VNum = 2024, RareAmount = 1, Price = 30 }]
                }
            ]);

            Assert.AreEqual(2024, _saved.Single().ItemVNum);
        }
    }
}
