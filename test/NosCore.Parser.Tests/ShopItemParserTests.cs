//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Dto;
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
        private readonly List<ShopItemDto> _saved = [];
        private ShopItemParser _parser;
        private short? _dialog;

        [TestInitialize]
        public void Setup()
        {
            var shopDao = DaoMock.Create<ShopDto, int>();
            shopDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<ShopDto>
            {
                new() { ShopId = 12, MapNpcId = 1893 },
                new() { ShopId = 13, MapNpcId = 1894, ShopType = 36 },
            });
            var mapNpcDao = DaoMock.Create<MapNpcDto, int>();
            mapNpcDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(() => [new MapNpcDto { MapNpcId = 1894, VNum = 1364, Dialog = _dialog }]);
            var itemDao = DaoMock.Create<ItemDto, short>();
            itemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync([new ItemDto { VNum = 2082 }, new ItemDto { VNum = 2083 }]);
            var shopItemDao = DaoMock.Create<ShopItemDto, int>();
            shopItemDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<ShopItemDto>());
            shopItemDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ShopItemDto>>()))
                .Callback<IEnumerable<ShopItemDto>>(_saved.AddRange)
                .ReturnsAsync(true);
            _parser = new ShopItemParser(shopItemDao.Object, shopDao.Object, mapNpcDao.Object, itemDao.Object,
                new Mock<ILogger<ShopItemParser>>().Object, TestLocalizers.Log);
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
