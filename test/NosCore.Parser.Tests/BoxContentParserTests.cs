//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class BoxContentParserTests
    {
        private const short Chest = 1401;
        private const short Pack = 1564;

        private readonly List<ItemDto> _items = new();
        private readonly List<ItemDto> _savedItems = new();
        private readonly List<RollGeneratedItemDto> _rolls = new();
        private BoxContentParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = DaoMock.Create<ItemDto, short>();
            items.Setup(s => s.LoadAllAsync()).ReturnsAsync(_items);
            items.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ItemDto>>()))
                .Callback<IEnumerable<ItemDto>>(rows => _savedItems.AddRange(rows))
                .ReturnsAsync(true);
            var rolls = DaoMock.Create<RollGeneratedItemDto, short>();
            rolls.Setup(s => s.LoadAllAsync()).ReturnsAsync(new List<RollGeneratedItemDto>());
            rolls.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<RollGeneratedItemDto>>()))
                .Callback<IEnumerable<RollGeneratedItemDto>>(rows => _rolls.AddRange(rows))
                .ReturnsAsync(true);
            _parser = new BoxContentParser(items.Object, rolls.Object, NullLogger<BoxContentParser>.Instance, TestLocalizers.Log);
        }

        [TestMethod]
        public async Task AChestGivingOneOfItsListRollsEachLineAlike()
        {
            Items(Chest, 1218, 447, 448, 2187, 1219, 287);

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.BoxEffect, _savedItems.Single().Effect);
            CollectionAssert.AreEqual(new short[] { 1218, 447, 448, 2187, 1219, 287 }, _rolls.Select(r => r.ItemGeneratedVNum).ToArray());
            Assert.IsTrue(_rolls.All(r => r.Probability == 1 && r.OriginalItemVNum == Chest));
        }

        [TestMethod]
        public async Task APackGivesEveryLineWithItsAmount()
        {
            Items(Pack, 1130, 1131, 1122);

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.ItemPack, _savedItems.Single().Effect);
            CollectionAssert.AreEqual(new short[] { 1, 1, 70 }, _rolls.Select(r => r.ItemGeneratedAmount).ToArray());
        }

        [TestMethod]
        [DataRow((short)13313, (short)2519, (short)50)]
        [DataRow((short)13683, (short)13677, (short)1)]
        [DataRow((short)13803, (short)4356, (short)1)]
        public async Task ASealedItemGivesWhatItSeals(short sealedItem, short content, short amount)
        {
            Items(sealedItem, content);

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.ItemPack, _savedItems.Single().Effect);
            Assert.AreEqual(content, _rolls.Single().ItemGeneratedVNum);
            Assert.AreEqual(amount, _rolls.Single().ItemGeneratedAmount);
        }

        [TestMethod]
        public async Task ABoxListingAMissingItemIsLeftAlone()
        {
            Items(Chest, 1218, 447);

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(0, _savedItems.Count);
            Assert.AreEqual(0, _rolls.Count);
        }

        [TestMethod]
        public async Task ARaidBoxRollsAtTheRaidDesignAndHandsItsRarityToEquipment()
        {
            const short hatusBox = 185;
            _items.Add(new ItemDto { VNum = hatusBox, ItemType = ItemType.Box });
            _items.AddRange(new short[] { 565, 568, 571, 574, 577, 580, 583, 586, 1430, 1429, 2516, 2439, 9385 }
                .Select(v => new ItemDto { VNum = v, ItemType = ItemType.Shell }));
            _items.AddRange(new short[] { 199, 940, 941, 4979 }.Select(v => new ItemDto { VNum = v, ItemType = ItemType.Weapon }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.BoxEffect, _savedItems.Single().Effect);
            Assert.AreEqual(17, _rolls.Count);
            Assert.IsTrue(_rolls.All(r => r.OriginalItemDesign == BoxContents.Act4RaidDesign && r.MinimumOriginalItemRare == -2
                && r.MaximumOriginalItemRare == 8 && r.Probability == 1));
            CollectionAssert.AreEquivalent(new short[] { 199, 940, 941, 4979 },
                _rolls.Where(r => r.IsRareRandom).Select(r => r.ItemGeneratedVNum).ToArray());
            Assert.AreEqual(5, _rolls.Single(r => r.ItemGeneratedVNum == 1429).ItemGeneratedAmount);
        }

        [TestMethod]
        public async Task ARaidBoxOutsideAct4RollsAtTheDefaultDesign()
        {
            const short motherCubyBox = 4684;
            _items.Add(new ItemDto { VNum = motherCubyBox, ItemType = ItemType.Box });
            _items.AddRange(new short[] { 315, 321, 9357 }.Select(v => new ItemDto { VNum = v, ItemType = ItemType.Armor }));
            _items.AddRange(new short[] { 262, 265, 268, 26, 40, 54 }.Select(v => new ItemDto { VNum = v, ItemType = ItemType.Weapon }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.BoxEffect, _savedItems.Single().Effect);
            Assert.AreEqual(9, _rolls.Count);
            Assert.IsTrue(_rolls.All(r => r.OriginalItemDesign == 0 && r.IsRareRandom));
        }

        [TestMethod]
        public async Task ABoxCanGiveMoreThanAByteOfOneItem()
        {
            const short featherBox = 5749;
            Items(featherBox, 2282);

            await _parser.InsertBoxContentsAsync();

            CollectionAssert.Contains(_rolls.Select(r => r.ItemGeneratedAmount).ToArray(), (short)999);
        }

        [TestMethod]
        public async Task ARaidBoxTakesItsContentsFromItsRaidNumber()
        {
            const short defensiveBattleChest = 9912;
            const int defensiveBattle = 37;
            _items.Add(new ItemDto { VNum = defensiveBattleChest, Effect = ItemEffectType.SimpleRaidBox, EffectValue = defensiveBattle, ItemType = ItemType.Special });
            var contents = BoxContents.Raids[defensiveBattle].Sets.SelectMany(set => set).ToList();
            _items.AddRange(contents.Select(c => c.VNum).Distinct().Select(v => new ItemDto { VNum = v }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.SimpleRaidBox, _savedItems.Single().Effect);
            CollectionAssert.AreEqual(contents.Select(c => c.VNum).ToArray(), _rolls.Select(r => r.ItemGeneratedVNum).ToArray());
        }

        [TestMethod]
        [DataRow((short)9833, ItemEffectType.SimpleRaidBox, ItemEffectType.SimpleRaidBox)]
        [DataRow((short)9877, ItemEffectType.ApplySkinPartner, ItemEffectType.SimpleRaidBox)]
        [DataRow((short)1877, (ItemEffectType)313, ItemEffectType.BoxEffect)]
        public async Task OnlyARaidsRewardBoxIsKeptAsOne(short box, ItemEffectType clientEffect, ItemEffectType kept)
        {
            _items.Add(new ItemDto { VNum = box, Effect = clientEffect, ItemType = ItemType.Special, IsRaidItem = true });
            _items.AddRange(BoxContents.All[box].Sets.SelectMany(set => set).Select(c => c.VNum).Distinct().Select(v => new ItemDto { VNum = v }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(kept, _savedItems.Single().Effect);
        }

        [TestMethod]
        public async Task ALegendaryRaidBoxRollsItsRaidBoxAndGivesEquipmentLegendary()
        {
            const short legendaryCubyBox = 13700;
            _items.Add(new ItemDto { VNum = legendaryCubyBox, Effect = ItemEffectType.LegendaryRaidBox, ItemType = ItemType.Special });
            _items.AddRange(new short[] { 315, 321, 9357 }.Select(v => new ItemDto { VNum = v, ItemType = ItemType.Armor }));
            _items.AddRange(new short[] { 262, 265, 268, 26, 40, 54 }.Select(v => new ItemDto { VNum = v, ItemType = ItemType.Weapon }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.SimpleRaidBox, _savedItems.Single().Effect);
            Assert.AreEqual(9, _rolls.Count);
            Assert.IsTrue(_rolls.All(r => r.OriginalItemDesign == 0 && r.ItemGeneratedRare == BoxContents.LegendaryRare));
        }

        [TestMethod]
        public async Task APhenomenalAct4RaidBoxRollsAtTheDefaultDesignAndOnlyEquipmentTakesItsRarity()
        {
            const short phenomenalHatusBox = 13747;
            const int hatus = 2;
            _items.Add(new ItemDto { VNum = phenomenalHatusBox, Effect = ItemEffectType.PhenomenalHardcoreAct4RaidBox, EffectValue = hatus, ItemType = ItemType.Special });
            var contents = BoxContents.All[BoxContents.HardcoreAct4RaidBoxes[hatus]].Sets.SelectMany(set => set).ToList();
            var weapon = contents[0].VNum;
            _items.AddRange(contents.Select(c => c.VNum).Distinct()
                .Select(v => new ItemDto { VNum = v, ItemType = v == weapon ? ItemType.Weapon : ItemType.Main }));

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.SimpleRaidBox, _savedItems.Single().Effect);
            Assert.IsTrue(_rolls.All(r => r.OriginalItemDesign == 0));
            CollectionAssert.AreEqual(new short[] { weapon }, _rolls.Where(r => r.ItemGeneratedRare == BoxContents.PhenomenalRare).Select(r => r.ItemGeneratedVNum).ToArray());
            Assert.IsTrue(_rolls.Where(r => r.ItemGeneratedVNum != weapon).All(r => r.ItemGeneratedRare == null));
        }

        [TestMethod]
        public async Task ABoxWithoutARaidNumberIsNoRaidBox()
        {
            _items.Add(new ItemDto { VNum = 302, Effect = ItemEffectType.BoxEffect, ItemType = ItemType.Box });
            _items.AddRange(BoxContents.Raids.Values.SelectMany(b => b.Sets).SelectMany(set => set).Select(c => c.VNum).Distinct()
                .Select(v => new ItemDto { VNum = v }));

            await _parser.InsertBoxContentsAsync();

            Assert.IsFalse(_rolls.Any(r => r.OriginalItemVNum == 302));
        }

        [TestMethod]
        public async Task APairChestRollsEachPairAsOneSetForItsWearer()
        {
            const short pairChest = 1463;
            Items(pairChest, 666, 557, 681, 560, 684, 563, 728, 548, 737, 551, 746, 554);

            await _parser.InsertBoxContentsAsync();

            Assert.AreEqual(ItemEffectType.ClassBox, _savedItems.Single().Effect);
            Assert.AreEqual(6, _rolls.Select(r => r.RollGroup).Distinct().Count());
            CollectionAssert.AreEquivalent(new short[] { 666, 557 },
                _rolls.Where(r => r.RollGroup == 0).Select(r => r.ItemGeneratedVNum).ToArray());
        }

        [TestMethod]
        public async Task AnUnknownRelictIsLeftForTheArchaeologistAtItsFee()
        {
            Items(1878, 4056, 4057, 4058, 4059, 4060, 2347, 2348, 2349);

            await _parser.InsertBoxContentsAsync();

            var relict = _savedItems.Single();
            Assert.AreEqual(ItemEffectType.Relict, relict.Effect);
            Assert.AreEqual(10000, relict.EffectValue);
            Assert.AreEqual(60, relict.LevelMinimum);
            Assert.AreEqual(8, _rolls.Count);
        }

        private void Items(params short[] vnums) => _items.AddRange(vnums.Select(v => new ItemDto { VNum = v }));
    }
}
