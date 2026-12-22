//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class EquipmentSetParserTests
    {
        private const short Bracelet = 8850;
        private const short Ring = 8853;
        private const short Necklace = 8856;

        private readonly List<ItemDto> _items = new();
        private readonly List<EquipmentSetPieceDto> _pieces = new();
        private readonly List<BCardDto> _bCards = new();
        private EquipmentSetParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync(_items);
            var sets = DaoMock.Create<EquipmentSetDto, short>();
            sets.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<EquipmentSetDto>>())).ReturnsAsync(true);
            var pieces = DaoMock.Create<EquipmentSetPieceDto, short>();
            pieces.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<EquipmentSetPieceDto>>()))
                .Callback<IEnumerable<EquipmentSetPieceDto>>(r => _pieces.AddRange(r))
                .ReturnsAsync(true);
            var bCards = DaoMock.Create<BCardDto, int>();
            bCards.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(r => _bCards.AddRange(r))
                .ReturnsAsync(true);
            _parser = new EquipmentSetParser(items.Object, sets.Object, pieces.Object, bCards.Object,
                NullLogger<EquipmentSetParser>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task TheDimensioniteJewelsRaiseAllAttacksByThreePercent()
        {
            _items.AddRange(new[] { Bracelet, Ring, Necklace }.Select(vnum => new ItemDto { VNum = vnum }));

            await _parser.InsertEquipmentSetsAsync();

            var bonus = _bCards.Single();
            Assert.AreEqual(BCardEffect.ItemAttackIncreased, bonus.Effect());
            Assert.AreEqual(3, bonus.FirstData);
            CollectionAssert.AreEquivalent(new[] { Bracelet, Ring, Necklace },
                _pieces.Where(p => p.EquipmentSetId == bonus.EquipmentSetId).Select(p => p.ItemVNum).ToArray());
        }

        [TestMethod]
        public async Task ASetMissingAPieceIsSkipped()
        {
            _items.Add(new ItemDto { VNum = Bracelet });
            _items.Add(new ItemDto { VNum = Ring });

            await _parser.InsertEquipmentSetsAsync();

            Assert.AreEqual(0, _pieces.Count);
            Assert.AreEqual(0, _bCards.Count);
        }

        [TestMethod]
        public void NoSetListsAPieceTwice()
        {
            foreach (var set in EquipmentSets.All)
            {
                CollectionAssert.AllItemsAreUnique(set.Pieces.SelectMany(p => p).ToArray());
            }
        }
    }
}
