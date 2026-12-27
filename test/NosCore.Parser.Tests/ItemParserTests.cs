//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ItemParserTests
    {
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<ItemDto, short>> _itemDaoMock;
        private Mock<IDao<BCardDto, int>> _bCardDaoMock;
        private readonly TempFolder _tempFolder = new();
        private List<ItemDto> _savedItems;
        private List<BCardDto> _savedBCards;

        [TestInitialize]
        public void Setup()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _itemDaoMock = DaoMock.Create<ItemDto, short>();
            _bCardDaoMock = DaoMock.Create<BCardDto, int>();
            _savedItems = [];
            _savedBCards = [];

            _itemDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ItemDto>>()))
                .Callback<IEnumerable<ItemDto>>(items => _savedItems.AddRange(items))
                .ReturnsAsync(true);

            _bCardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => _savedBCards.AddRange(cards))
                .ReturnsAsync(true);
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private void CreateTestFile(string content)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "Item.dat"), content);
        }

        private static string CreateItemData(
            short vnum = 1,
            long price = 100,
            string name = "TestItem",
            int indexType = 0,
            int indexSubType = 0,
            int indexItemType = 0,
            int equipmentSlot = -1,
            int morph = 0,
            int look = 0,
            int typeValue = 0,
            int typeClass = 0,
            string flags = "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0",
            string data = "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0",
            string buff = "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0")
        {
            // Format: lines have a leading tab so keyword is at index 1 after splitting
            return $"\tVNUM\t{vnum}\t{price}\r\n" +
                   $"\tNAME\t{name}\r\n" +
                   $"\tINDEX\t{indexType}\t{indexSubType}\t{indexItemType}\t{equipmentSlot}\t{morph}\t{look}\t0\r\n" +
                   $"\tTYPE\t{typeValue}\t{typeClass}\r\n" +
                   $"\tFLAG\t{flags}\r\n" +
                   $"\tDATA\t{data}\r\n" +
                   $"\tBUFF\t{buff}\r\n" +
                   "\tLINEDESC\t0\r\n" +
                   "Test Description\r\n" +
                   "END";
        }

        [TestMethod]
        public async Task ItemParser_NegativeFirstValueSelectsTheSecondSubtype()
        {
            CreateTestFile(CreateItemData(vnum: 119, buff: "11\t-40\t40\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.Type == BCardType.CardType.Block);
            Assert.AreEqual(12, card.SubType);
            Assert.AreEqual(10, card.FirstData);
            Assert.AreEqual(10, card.SecondData);
        }

        [TestMethod]
        [DataRow("0", BCardRecipient.None)]
        [DataRow("1", BCardRecipient.Enemy)]
        [DataRow("2", BCardRecipient.Caster)]
        public async Task ItemParser_ReadsWhoAnEffectIsFor(string field, BCardRecipient expected)
        {
            CreateTestFile(CreateItemData(vnum: 4449, buff: $"25\t32\t3088\t0\t{field}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(expected, _savedBCards.Single().Recipient);
        }

        [TestMethod]
        public async Task ItemParser_RangedWeaponsReloadFromTheirClassAmmunition()
        {
            const string separator = "\n#========================================================\n";
            CreateTestFile(string.Join(separator,
                CreateItemData(vnum: 8, indexItemType: 5, equipmentSlot: 5, typeValue: 1, typeClass: 1),
                CreateItemData(vnum: 68, indexItemType: 5, equipmentSlot: 5, typeValue: 1, typeClass: 2),
                CreateItemData(vnum: 32, indexItemType: 6, equipmentSlot: 0, typeValue: 1, typeClass: 4),
                CreateItemData(vnum: 86, indexItemType: 8, equipmentSlot: 5, typeValue: 1, typeClass: 8),
                CreateItemData(vnum: 2083, indexType: 2, indexSubType: 7)));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual((short)2081, _savedItems.Single(i => i.VNum == 8).AmmunitionVNum);
            Assert.AreEqual((short)2082, _savedItems.Single(i => i.VNum == 68).AmmunitionVNum);
            Assert.AreEqual((short)2083, _savedItems.Single(i => i.VNum == 32).AmmunitionVNum);
            Assert.AreEqual((short)0, _savedItems.Single(i => i.VNum == 86).AmmunitionVNum);
            Assert.AreEqual((short)0, _savedItems.Single(i => i.VNum == 2083).AmmunitionVNum);
        }

        [TestMethod]
        public async Task ItemParser_TheSpeedBoosterGrantsItsCardAndAnimation()
        {
            CreateTestFile(CreateItemData(vnum: 5119));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.ItemVNum == 5119);
            Assert.AreEqual(BCardType.CardType.Buff, card.Type);
            Assert.AreEqual(336, card.SecondData);
            Assert.AreEqual(885, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_SpecialistCardsTakeTheUpgradeMaterialTheClientShowsForTheirVnum()
        {
            CreateTestFile(string.Join("\n#========================================================\n",
                CreateItemData(vnum: 901, indexSubType: 4, look: 1),
                CreateItemData(vnum: 4437, indexSubType: 4, look: 33),
                CreateItemData(vnum: 4500, indexSubType: 4, look: 17),
                CreateItemData(vnum: 4580, indexSubType: 4, look: 42),
                CreateItemData(vnum: 8889, indexSubType: 4, look: 55),
                CreateItemData(vnum: 1, indexSubType: 1, look: 55)));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(SpecialistUpgradeMaterial.Souls, _savedItems.Single(i => i.VNum == 901).SpecialistUpgradeMaterial);
            Assert.AreEqual(SpecialistUpgradeMaterial.Souls, _savedItems.Single(i => i.VNum == 4437).SpecialistUpgradeMaterial);
            Assert.AreEqual(SpecialistUpgradeMaterial.DragonParts, _savedItems.Single(i => i.VNum == 4500).SpecialistUpgradeMaterial);
            Assert.AreEqual(SpecialistUpgradeMaterial.HeroSouls, _savedItems.Single(i => i.VNum == 4580).SpecialistUpgradeMaterial);
            Assert.AreEqual(SpecialistUpgradeMaterial.HeroSoulsAndShards, _savedItems.Single(i => i.VNum == 8889).SpecialistUpgradeMaterial);
            Assert.AreEqual(SpecialistUpgradeMaterial.None, _savedItems.Single(i => i.VNum == 1).SpecialistUpgradeMaterial);
        }

        [TestMethod]
        public async Task ItemParser_BothSoundFlowersStartAFlowerQuest()
        {
            CreateTestFile(CreateItemData(vnum: 1086) + "\n#========================================================\n" + CreateItemData(vnum: 1087));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.IsTrue(_savedItems.All(i => i.Effect == ItemEffectType.SoundFlower));
            Assert.AreEqual(2, _savedItems.Count);
        }

        [TestMethod]
        public async Task ItemParser_IceFlowerOilGrantsHeatResistance()
        {
            CreateTestFile(CreateItemData(vnum: 5929));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(340, _savedBCards.Single(b => b.ItemVNum == 5929).SecondData);
            Assert.AreEqual(ItemEffectType.HeatResistance, _savedItems.Single().Effect);
        }

        [TestMethod]
        public async Task ItemParser_ZombieAntibioticsApplyTheCardTheirDataNames()
        {
            CreateTestFile(CreateItemData(vnum: 2178, indexType: 2, indexSubType: 4, data: "20\t0\t105\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var antibiotics = _savedItems.Single();
            Assert.AreEqual(ItemType.Magical, antibiotics.ItemType);
            Assert.AreEqual(ItemEffectType.ApplyCard, antibiotics.Effect);
            Assert.AreEqual(105, antibiotics.EffectValue);
        }

        [TestMethod]
        [DataRow(1, 1500, 0)]
        [DataRow(2, 0, 1500)]
        [DataRow(3, 1500, 1500)]
        public async Task ItemParser_MooncakesRestoreWhatTheirKindNames(int kind, int hp, int mp)
        {
            CreateTestFile(CreateItemData(vnum: 1300, indexType: 1, indexSubType: 6, data: $"220\t0\t{kind}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var mooncake = _savedItems.Single();
            Assert.AreEqual(ItemType.Event, mooncake.ItemType);
            Assert.AreEqual(hp, mooncake.Hp);
            Assert.AreEqual(mp, mooncake.Mp);
        }

        [TestMethod]
        public async Task ItemParser_MimisMedalLastsThreeDaysWithItsBonuses()
        {
            CreateTestFile(CreateItemData(vnum: 1187, indexType: 1, indexSubType: 4, data: "206\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(3, _savedItems.Single().EffectValue);
            CollectionAssert.AreEquivalent(
                new[] { (BCardEffect.ItemExpIncreased, 30), (BCardEffect.ItemIncreaseEarnedGold, 20), (BCardEffect.IncreaseFameReceived, 20) },
                _savedBCards.Where(b => b.ItemVNum == 1187).Select(b => (b.Effect(), b.FirstData)).ToList());
        }

        [TestMethod]
        [DataRow((short)13319, "18\t0", BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)]
        [DataRow((short)13527, "40\t1", BCardEffect.ElementResistanceWaterIncreased, 2)]
        [DataRow((short)13568, "42\t2", BCardEffect.DodgeAndDefencePercentDefenceIncreased, 12)]
        public async Task ItemParser_AFamilyBonusPrizeDoesWhatItsDescriptionSays(short vnum, string lineAndLevel, BCardEffect effect, int value)
        {
            CreateTestFile(CreateItemData(vnum: vnum, data: $"0\t0\t{lineAndLevel}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.ItemVNum == vnum);
            Assert.AreEqual(effect, card.Effect());
            Assert.AreEqual(value, card.FirstData);
        }

        [TestMethod]
        [DataRow("48\t0")]
        [DataRow("43\t3")]
        public async Task ItemParser_AFamilyBonusWithNothingToApplyHasNoCard(string lineAndLevel)
        {
            CreateTestFile(CreateItemData(vnum: 13400, data: $"0\t0\t{lineAndLevel}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.IsFalse(_savedBCards.Any(b => b.ItemVNum == 13400));
        }

        [TestMethod]
        public async Task ItemParser_AncelloansBlessingGrantsItsCard()
        {
            CreateTestFile(CreateItemData(vnum: 1286, indexType: 1, indexSubType: 4, data: "208\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(121, _savedBCards.Single(b => b.ItemVNum == 1286).SecondData);
        }

        [TestMethod]
        public async Task ItemParser_EreniasBlessingGrantsItsCard()
        {
            CreateTestFile(CreateItemData(vnum: 1284, indexType: 1, indexSubType: 4, data: "209\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.EreniasBlessing, _savedItems.Single().Effect);
            var granted = _savedBCards.Single(b => b.ItemVNum == 1284);
            Assert.AreEqual(BCardType.CardType.Buff, granted.Type);
            Assert.AreEqual(484, granted.SecondData);
        }

        [TestMethod]
        [DataRow((short)1859)]
        [DataRow((short)1924)]
        public async Task ItemParser_TheEventBagsLastThirtyDays(short vnum)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(30, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)5372, 6, 387)]
        [DataRow((short)9824, 5, 4002)]
        [DataRow((short)5837, 14, 663)]
        [DataRow((short)9776, 27, 1444)]
        [DataRow((short)13245, 36, 4183)]
        [DataRow((short)13580, 45, 4252)]
        [DataRow((short)13780, 55, 4333)]
        [DataRow((short)13872, 57, 4445)]
        public async Task ItemParser_SpecialistWingsGrantTheirDesignsCard(short vnum, int design, int card)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 1, indexSubType: 4, data: $"650\t0\t{design}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(design, _savedItems.Single().EffectValue);
            Assert.AreEqual(card, _savedBCards.Single(b => b.ItemVNum == vnum).SecondData);
        }

        [TestMethod]
        [DataRow((short)13886, ItemEffectType.ChampionExperienceCard, 10_000_000, 60)]
        [DataRow((short)13889, ItemEffectType.ChampionExperienceCard, 100_000_000, 90)]
        [DataRow((short)13593, ItemEffectType.FairyExperienceCard, 1_000, 0)]
        [DataRow((short)13883, ItemEffectType.FairyExperienceCard, 50_000, 0)]
        [DataRow((short)13594, ItemEffectType.SteamDroneExperienceCard, 150, 0)]
        public async Task ItemParser_ExperienceCardsKnowWhatTheyGive(short vnum, ItemEffectType effect, int experience, int championLevel)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 1, indexSubType: 6, data: "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedItems.Single();
            Assert.AreEqual(effect, card.Effect);
            Assert.AreEqual(experience, card.EffectValue);
            Assert.AreEqual(championLevel, card.LevelMinimum);
        }

        [TestMethod]
        [DataRow((short)4129, 50, 80)]
        [DataRow((short)8672, 80, 110)]
        public async Task ItemParser_AFairyKnowsItsHighestLevel(short vnum, int firstLevel, int lastLevel)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 4, indexSubType: 3, indexItemType: 3, equipmentSlot: 10,
                data: $"1\t{firstLevel}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var fairy = _savedItems.Single();
            Assert.AreEqual(firstLevel, fairy.ElementRate);
            Assert.AreEqual(lastLevel, fairy.MaxElementRate);
        }

        [TestMethod]
        [DataRow((short)1285)]
        [DataRow((short)1499)]
        [DataRow((short)5210)]
        public async Task ItemParser_EachGuardianAngelsBlessingGrantsItsCard(short vnum)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 1, indexSubType: 4, data: "210\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.GuardianAngelsBlessing, _savedItems.Single().Effect);
            Assert.AreEqual(122, _savedBCards.Single(b => b.ItemVNum == vnum).SecondData);
        }

        [TestMethod]
        [DataRow((short)2087, "8", 2)]
        [DataRow((short)2128, "12", 3)]
        public async Task ItemParser_ABandageStopsBleedingsUpToItsLevel(short vnum, string level, int expectedLevel)
        {
            CreateTestFile(CreateItemData(vnum: vnum, buff: $"25\t0\t{level}\t4\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.Bandage, _savedItems.Single().Effect);
            var cleanse = _savedBCards.Single(b => b.ItemVNum == vnum);
            Assert.AreEqual(BCardEffect.BuffCancelGroupOfEffects, cleanse.Effect());
            Assert.AreEqual(0, cleanse.FirstData);
            Assert.AreEqual(expectedLevel, cleanse.SecondData);
        }

        [TestMethod]
        [DataRow((short)1365)]
        [DataRow((short)9039)]
        public async Task ItemParser_MarksTheSoulRevivalStones(short vnum)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.SoulRevival, _savedItems.Single().Effect);
            Assert.AreEqual(10_000, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)392, 0)]
        [DataRow((short)396, 4)]
        public async Task ItemParser_MarksTheMinigameChestsWithTheirLevel(short vnum, int level)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.MinigameChest, _savedItems.Single().Effect);
            Assert.AreEqual(level, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)5107, ItemEffectType.EventSpUpgradeScroll, UpgradePacketType.UpgradeSpChiken)]
        [DataRow((short)907, ItemEffectType.EventSpecialist, UpgradePacketType.UpgradeSpChiken)]
        [DataRow((short)5207, ItemEffectType.EventSpUpgradeScroll, UpgradePacketType.UpgradeSpPyjama)]
        [DataRow((short)900, ItemEffectType.EventSpecialist, UpgradePacketType.UpgradeSpPyjama)]
        [DataRow((short)5519, ItemEffectType.EventSpUpgradeScroll, UpgradePacketType.UpgradeSpPirate)]
        [DataRow((short)4100, ItemEffectType.EventSpecialist, UpgradePacketType.UpgradeSpPirate)]
        public async Task ItemParser_LinksTheEventCardsToTheirScrollWindow(short vnum, ItemEffectType effect,
            UpgradePacketType window)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(effect, _savedItems.Single().Effect);
            Assert.AreEqual((int)window, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)5874)]
        [DataRow((short)9112)]
        public async Task ItemParser_MarksTheCostumeFusionItems(short vnum)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.CostumeFusion, _savedItems.Single().Effect);
        }

        [TestMethod]
        [DataRow((short)4644, true)]
        [DataRow((short)8915, true)]
        [DataRow((short)4643, false)]
        public async Task ItemParser_MarksTheGlovesThatOnlyCombineWithThemselves(short vnum, bool expected)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(expected, _savedItems.Single().CombinesOnlyWithItself);
        }

        [TestMethod]
        [DataRow((short)1014, MaterialType.CellaPowder)]
        [DataRow((short)2748, MaterialType.DimensiolithShard)]
        [DataRow((short)1364, MaterialType.HigherSpProtectionScroll)]
        [DataRow((short)9465, MaterialType.DragonCardProtectionScroll)]
        [DataRow((short)9924, MaterialType.PremiumLowerSpProtectionScroll)]
        [DataRow((short)2516, MaterialType.SmallObsidianOfCompletion)]
        [DataRow((short)2521, MaterialType.TopazOfCompletion)]
        [DataRow((short)2624, MaterialType.OrcHerosJewel)]
        [DataRow((short)13793, MaterialType.PolishedDimensiolith)]
        [DataRow((short)1012, MaterialType.SeedOfPower)]
        [DataRow((short)1, MaterialType.None)]
        public async Task ItemParser_MarksTheUpgradeMaterials(short vnum, MaterialType expected)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(expected, _savedItems.Single().Material);
        }

        // Holy Mage's resistances (4 fire, 4 water, 4 light, 16 shadow) would make it a shadow card by the
        // resistance rule; the client shows it as a light card, which the hardcoded element must keep.
        private const string HolyMageData = "1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t3\t6\t4\t4\t4\t16\t0\t35\t7";

        [TestMethod]
        public async Task ItemParser_TheHardcodedSpecialistElementWinsOverItsResistances()
        {
            CreateTestFile(CreateItemData(vnum: 906, indexSubType: 4, equipmentSlot: 12, data: HolyMageData));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ElementType.Light, _savedItems.Single().Element);
        }

        [TestMethod]
        public async Task ItemParser_ASpecialistTakesTheElementOfItsHighestResistance()
        {
            CreateTestFile(CreateItemData(vnum: 914, indexSubType: 4, equipmentSlot: 12, data: HolyMageData));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ElementType.Dark, _savedItems.Single().Element);
        }

        [TestMethod]
        public async Task ItemParser_AWeaponReadsItsCriticalDamageAndHasNoResistance()
        {
            CreateTestFile(CreateItemData(vnum: 1, equipmentSlot: 0, typeClass: 1,
                data: "1\t20\t28\t20\t4\t70\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var weapon = _savedItems.Single();
            Assert.AreEqual(4, weapon.CriticalLuckRate);
            Assert.AreEqual(70, weapon.CriticalRate);
            Assert.AreEqual(0, weapon.FireResistance);
        }

        [TestMethod]
        public async Task ItemParser_GlovesReadTheirResistances()
        {
            CreateTestFile(CreateItemData(vnum: 315, indexSubType: 2, equipmentSlot: 3,
                data: "30\t20\t20\t20\t0\t8\t2\t3\t0\t5\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var gloves = _savedItems.Single();
            Assert.AreEqual(8, gloves.FireResistance);
            Assert.AreEqual(2, gloves.WaterResistance);
            Assert.AreEqual(3, gloves.LightResistance);
            Assert.AreEqual(5, gloves.DarkResistance);
            Assert.AreEqual(0, gloves.CriticalRate);
        }

        [TestMethod]
        public async Task ItemParser_APartnerSpecialistTakesTheElementItsRowNames()
        {
            CreateTestFile(CreateItemData(vnum: 4815, indexType: 8, indexSubType: 4, equipmentSlot: 12,
                data: "1\t1\t10\t2\t0\t0\t0\t0\t0\t0\t0\t0\t12\t10\t5\t3\t15\t0\t30\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedItems.Single();
            Assert.AreEqual(ElementType.Fire, card.Element);
            Assert.AreEqual(ElementType.Neutral, card.SecondaryElement);
        }

        [TestMethod]
        public async Task ThePetTrainerCardIsOfTheShadowAlone()
        {
            CreateTestFile(CreateItemData(vnum: 8569, indexType: 8, indexSubType: 4, equipmentSlot: 12,
                data: "1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t1\t0\t48\t10\t10\t10\t10\t0\t80\t23"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedItems.Single();
            Assert.AreEqual(ElementType.Dark, card.Element);
            Assert.AreEqual(ElementType.Neutral, card.SecondaryElement);
        }

        [TestMethod]
        [DataRow(2, MaterialType.SmallRubyOfCompletion)]
        [DataRow(14, MaterialType.SmallSapphireOfCompletion)]
        [DataRow(25, MaterialType.ObsidianOfCompletion)]
        [DataRow(26, MaterialType.TopazOfCompletion)]
        [DataRow(34, MaterialType.SmallObsidianOfCompletion)]
        [DataRow(39, MaterialType.OrcHerosJewel)]
        [DataRow(48, MaterialType.AncientMagicDragonCrystal)]
        [DataRow(54, MaterialType.RichEnergySource)]
        [DataRow(55, MaterialType.PolishedDimensiolith)]
        [DataRow(1, MaterialType.None)]
        public async Task ItemParser_GivesEachSpecialistItsPerfectionStone(int look, MaterialType expected)
        {
            CreateTestFile(CreateItemData(vnum: 901, indexSubType: 4, equipmentSlot: 12, look: look));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemType.Specialist, _savedItems.Single().ItemType);
            Assert.AreEqual(expected, _savedItems.Single().PerfectionMaterial);
        }

        [TestMethod]
        public async Task ItemParser_OnlySpecialistsHaveAPerfectionStone()
        {
            CreateTestFile(CreateItemData(vnum: 1, look: 2));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(MaterialType.None, _savedItems.Single().PerfectionMaterial);
        }

        [TestMethod]
        [DataRow((short)1269, ItemEffectType.MinigameDurabilityCoupon, 300)]
        [DataRow((short)1271, ItemEffectType.ProductionCoupon, 500)]
        public async Task ItemParser_MarksTheMinilandCoupons(short vnum, ItemEffectType effect, int points)
        {
            CreateTestFile(CreateItemData(vnum: vnum));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(effect, _savedItems.Single().Effect);
            Assert.AreEqual(points, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)3117, 0, MinigameType.Quarry)]
        [DataRow((short)3118, 3, MinigameType.Sawmill)]
        [DataRow((short)3128, 11, MinigameType.Fishpond)]
        [DataRow((short)3130, 0, MinigameType.Typewriter)]
        [DataRow((short)3131, 0, MinigameType.MemoryTable)]
        public async Task ItemParser_ReadsTheMinigameOfAMinilandObject(short vnum, int slot, MinigameType expected)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 3, indexSubType: 2, equipmentSlot: slot,
                data: "3000\t0\t2\t0\t0\t0\t2114\t2\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(expected, _savedItems.Single().MinigameType);
        }

        [TestMethod]
        [DataRow((short)3120, 9, 30, ReputationType.GreenSoldier)]
        [DataRow((short)3121, 1, 40, ReputationType.GreenExpert)]
        [DataRow((short)3128, 11, 50, ReputationType.GreenLeader)]
        [DataRow((short)3130, 0, 30, ReputationType.GreenSoldier)]
        [DataRow((short)3131, 0, 30, ReputationType.GreenSoldier)]
        public async Task ItemParser_SetsWhatAPlayerNeedsToPlayAMinigame(short vnum, int slot, int level, ReputationType reputation)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 3, indexSubType: 2, equipmentSlot: slot,
                data: "3000\t0\t2\t0\t0\t0\t2114\t2\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(level, _savedItems.Single().LevelMinimum);
            Assert.AreEqual((byte)reputation, _savedItems.Single().ReputationMinimum);
        }

        [TestMethod]
        public async Task ItemParser_AnItemThatIsNotAMinigameHasNone()
        {
            CreateTestFile(CreateItemData(vnum: 1));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.IsNull(_savedItems.Single().MinigameType);
        }

        [TestMethod]
        public async Task ItemParser_AnItemWithItsOwnBuffKeepsIt()
        {
            CreateTestFile(CreateItemData(vnum: 5929, buff: "25\t400\t1340\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(335, _savedBCards.Single(b => b.ItemVNum == 5929).SecondData);
        }

        [TestMethod]
        public async Task ItemParser_PositiveFirstValueKeepsTheFirstSubtype()
        {
            CreateTestFile(CreateItemData(vnum: 120, buff: "11\t40\t40\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.Type == BCardType.CardType.Block);
            Assert.AreEqual(11, card.SubType);
            Assert.AreEqual(10, card.FirstData);
        }

        [TestMethod]
        public async Task ItemParser_TheLowBitsOfAPositiveFirstValueAreFlagsNotValue()
        {
            CreateTestFile(CreateItemData(vnum: 121, buff: "11	41	40	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.Type == BCardType.CardType.Block);
            Assert.AreEqual(10, card.FirstData);
            Assert.IsTrue(card.IsLevelScaled);
        }

        [TestMethod]
        public async Task ItemParser_SubtypeIndexShiftsByTen()
        {
            CreateTestFile(CreateItemData(vnum: 117, buff: "11\t-24\t60\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.Type == BCardType.CardType.Block);
            Assert.AreEqual(22, card.SubType);
            Assert.AreEqual(6, card.FirstData);
        }

        [TestMethod]
        [DataRow((short)1906, 20, 2368)]
        [DataRow((short)5834, 20, 3693)]
        [DataRow((short)9085, 22, 2530)]
        [DataRow((short)9090, 21, 2936)]
        [DataRow((short)13752, 24, 3770)]
        public async Task ItemParser_AMountGetsItsSpeedAndItsLook(short vnum, int speed, int morph)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 1, indexSubType: 4, equipmentSlot: 0, morph: -1,
                data: "1000\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var mount = _savedItems.Single();
            Assert.AreEqual((byte)speed, mount.Speed);
            Assert.AreEqual((short)morph, mount.Morph);
            Assert.AreEqual(3000, mount.WaitDelay);
        }

        [TestMethod]
        public async Task ItemParser_AMountThatGivesABuffGetsItsCard()
        {
            CreateTestFile(CreateItemData(vnum: 13752, indexType: 1, indexSubType: 4, equipmentSlot: 0, morph: -1,
                data: "1000\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.ItemVNum == 13752);
            Assert.AreEqual(BCardType.CardType.Buff, card.Type);
            Assert.AreEqual(4328, card.SecondData);
        }

        [TestMethod]
        public void EveryMountHasASpeedAndALook()
        {
            foreach (var (vnum, mount) in Mounts.All)
            {
                Assert.IsTrue(mount.Speed > 0 && mount.Morph > 0, $"mount {vnum}");
            }
        }

        [TestMethod]
        public async Task ItemParser_PartnerSkinTakesItsLookFromData()
        {
            CreateTestFile(CreateItemData(vnum: 1103, indexType: 1, indexSubType: 4, equipmentSlot: 0, morph: 1103,
                data: "305\t0\t1100\t317\t0\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var skin = _savedItems.Single();
            Assert.AreEqual(ItemType.Special, skin.ItemType);
            Assert.AreEqual(ItemEffectType.ApplySkinPartner, skin.Effect);
            Assert.AreEqual(317, skin.EffectValue);
            Assert.AreEqual((short)1100, skin.Morph);
            Assert.AreEqual((byte)2, skin.Speed);
        }

        [TestMethod]
        public async Task ItemParser_SpecialistSkinTakesItsLookAndTheCardItFits()
        {
            CreateTestFile(CreateItemData(vnum: 9227, indexType: 1, indexSubType: 4, equipmentSlot: 0, morph: 4441,
                data: "306\t0\t37\t37\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var skin = _savedItems.Single();
            Assert.AreEqual(ItemType.Special, skin.ItemType);
            Assert.AreEqual(ItemEffectType.SpecialistSkin, skin.Effect);
            Assert.AreEqual((short)37, skin.Morph);
            Assert.AreEqual(38, skin.EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_ACampfireKitNamesTheNpcItPutsUp()
        {
            CreateTestFile(CreateItemData(vnum: 1375, indexType: 1, indexSubType: 4, equipmentSlot: -1,
                data: "550\t0\t956\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var kit = _savedItems.Single();
            Assert.AreEqual(ItemType.Special, kit.ItemType);
            Assert.AreEqual(ItemEffectType.CookingStation, kit.Effect);
            Assert.AreEqual(956, kit.EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_ParsesSingleItem()
        {
            var content = CreateItemData(vnum: 1, price: 500, name: "Sword");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(1, _savedItems[0].VNum);
            Assert.AreEqual(500, _savedItems[0].Price);
            Assert.AreEqual("Sword", _savedItems[0].NameI18NKey);
        }

        [TestMethod]
        public async Task ItemParser_ParsesMultipleItems()
        {
            var content = CreateItemData(vnum: 1, name: "Item1") + "\n#========================================================\n" +
                          CreateItemData(vnum: 2, name: "Item2") + "\n#========================================================\n" +
                          CreateItemData(vnum: 3, name: "Item3");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(3, _savedItems.Count);
        }

        [TestMethod]
        public async Task ItemParser_DeduplicatesByVNum()
        {
            var content = CreateItemData(vnum: 1, name: "Item1") + "\n#========================================================\n" +
                          CreateItemData(vnum: 1, name: "Item1Duplicate");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
        }

        [TestMethod]
        public async Task ItemParser_ParsesWeaponType()
        {
            // Equipment type is determined by INDEX field
            // indexType=4 (Equipment), indexItemType=0 (Weapon subtype), equipmentSlot=0 (MainWeapon)
            var content = CreateItemData(
                vnum: 1,
                indexType: 4,
                indexSubType: 0,
                indexItemType: 0,
                equipmentSlot: 0,
                typeClass: 1
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(ItemType.Weapon, _savedItems[0].ItemType);
            Assert.AreEqual(EquipmentType.MainWeapon, _savedItems[0].EquipmentSlot);
        }

        [TestMethod]
        public async Task ItemParser_ParsesArmorType()
        {
            // INDEX[0][2]=4 (Equipment pocket), INDEX[0][3]=1 (Armor suffix) → ItemType = "01" = Armor
            // Equipment slot at INDEX[0][5] = 1 (Armor)
            var content = CreateItemData(
                vnum: 100,
                indexType: 4,
                indexSubType: 1,  // This is the itemType suffix (1 = Armor when combined with Equipment)
                indexItemType: 0,
                equipmentSlot: 1,
                typeClass: 1
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(ItemType.Armor, _savedItems[0].ItemType);
            Assert.AreEqual(EquipmentType.Armor, _savedItems[0].EquipmentSlot);
        }

        [TestMethod]
        public async Task ItemParser_ParsesNonDroppableFlag()
        {
            // IsDroppable = FLAG[0][6] == "0", so FLAG[0][6] = "1" means NOT droppable
            // FLAG[0][6] is position 4 in the flags string (6 - 2 for "" and "FLAG")
            var content = CreateItemData(
                vnum: 1,
                flags: "0\t0\t0\t0\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.IsFalse(_savedItems[0].IsDroppable);
        }

        [TestMethod]
        public async Task ItemParser_ParsesTradableItem()
        {
            var content = CreateItemData(
                vnum: 1,
                flags: "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.IsTrue(_savedItems[0].IsDroppable);
            Assert.IsTrue(_savedItems[0].IsTradable);
            Assert.IsTrue(_savedItems[0].IsSoldable);
        }

        [TestMethod]
        [DataRow("0\t0\t0\t0\t0\t0\t1\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0", true)]
        [DataRow("0\t0\t0\t0\t0\t0\t0\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0", false)]
        public async Task ItemParser_AWarehouseIsAlsoUsable(string flags, bool isWarehouse)
        {
            CreateTestFile(CreateItemData(vnum: 1, flags: flags));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(isWarehouse, _savedItems.Single().IsWarehouse);
        }

        [TestMethod]
        [DataRow((short)3112, 30L * 24 * 3600)]
        [DataRow((short)3004, 0L)]
        public async Task ItemParser_AThirtyDayWarehouseRunsOut(short vnum, long seconds)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 3, indexItemType: 0));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(seconds, _savedItems.Single().ItemValidTime);
        }

        [TestMethod]
        public async Task ItemParser_ParsesBCards()
        {
            var content = CreateItemData(
                vnum: 1,
                buff: "0\t1\t10\t100\t50\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.IsTrue(_savedBCards.Count > 0);
        }

        [TestMethod]
        public async Task ItemParser_HandlesEmptyFile()
        {
            CreateTestFile("");

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(0, _savedItems.Count);
        }

        [TestMethod]
        public async Task ItemParser_ParsesHeroicFlag()
        {
            // IsHeroic is at FLAG[0][22], which is the 20th position in flags string (22 - 2 for "" and "FLAG")
            var content = CreateItemData(
                vnum: 1,
                flags: "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t1\t0\t0\t0\t0"
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.IsTrue(_savedItems[0].IsHeroic);
        }

        [TestMethod]
        public async Task ItemParser_ARaidSealIsAMainItemKeptInTheRaidInventory()
        {
            var raidFlag = string.Join("\t", Enumerable.Repeat("0", 24)) + "\t1";
            CreateTestFile(CreateItemData(
                vnum: 1127,
                indexType: 1,
                indexSubType: 4,
                flags: raidFlag,
                data: "301\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.IsTrue(_savedItems[0].IsRaidItem);
            Assert.AreEqual(NoscorePocketType.Main, _savedItems[0].Type);
            Assert.AreEqual(ItemType.Special, _savedItems[0].ItemType);
            Assert.AreEqual((ItemEffectType)301, _savedItems[0].Effect);
        }

        [TestMethod]
        public async Task ItemParser_MountKeepsTheItemTypeOfItsIndexPocket()
        {
            CreateTestFile(CreateItemData(
                vnum: 5196,
                indexType: 1,
                indexSubType: 4,
                data: "1000\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(NoscorePocketType.Mount, _savedItems[0].Type);
            Assert.AreEqual(ItemType.Special, _savedItems[0].ItemType);
            Assert.AreEqual(ItemEffectType.Vehicle, _savedItems[0].Effect);
        }

        [TestMethod]
        public async Task ItemParser_ParsesConsumableItem()
        {
            var content = CreateItemData(
                vnum: 2000,
                indexType: 9,
                indexSubType: 0,
                indexItemType: 0,
                equipmentSlot: -1,
                data: "0\t0\t100\t0\t50\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"
            );
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(NoscorePocketType.Main, _savedItems[0].Type);
        }

        [TestMethod]
        public async Task ItemParser_WeaponLevelMinimumComesFromFirstDataField()
        {
            var content = CreateItemData(
                vnum: 1,
                indexType: 4,
                indexSubType: 0,
                indexItemType: 4,
                equipmentSlot: 0,
                typeClass: 1,
                data: "15\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(ItemType.Weapon, _savedItems[0].ItemType);
            Assert.AreEqual(15, _savedItems[0].LevelMinimum);
        }

        [TestMethod]
        public async Task ItemParser_ABookOfAPassiveKeepsTheLevelItAsksFor()
        {
            CreateTestFile(CreateItemData(vnum: 2782, indexType: 2, indexSubType: 4,
                data: "99\t0\t98\t147\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var book = _savedItems.Single();
            Assert.AreEqual(ItemEffectType.PassiveSkillBook, book.Effect);
            Assert.AreEqual(98, book.LevelMinimum);
            Assert.AreEqual(147, book.EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_ArmorLevelMinimumComesFromFirstDataField()
        {
            var content = CreateItemData(
                vnum: 2,
                indexType: 4,
                indexSubType: 1,
                indexItemType: 0,
                equipmentSlot: 1,
                typeClass: 1,
                data: "42\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(ItemType.Armor, _savedItems[0].ItemType);
            Assert.AreEqual(42, _savedItems[0].LevelMinimum);
        }

        [TestMethod]
        public async Task ItemParser_VNum5119OverridesEffectToSpeedBooster()
        {
            var content = CreateItemData(vnum: 5119);
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(ItemEffectType.SpeedBooster, _savedItems[0].Effect);
        }

        private static string Amulet(short vnum, int uses) =>
            CreateItemData(vnum: vnum, indexSubType: 3, indexItemType: 4, equipmentSlot: 11,
                data: $"1\t{uses}\t100\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0");

        [TestMethod]
        [DataRow((short)282, 3)]
        [DataRow((short)498, 2)]
        [DataRow((short)4574, 1)]
        public async Task ItemParser_AnUpgradeAmuletLastsTheUsesItsDataGives(short vnum, int uses)
        {
            CreateTestFile(Amulet(vnum, uses));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(uses, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        [DataRow((short)257, ItemEffectType.WeaponBettingProtectionAmulet, 3)]
        [DataRow((short)258, ItemEffectType.ArmorBettingProtectionAmulet, 3)]
        [DataRow((short)260, ItemEffectType.WeaponReinforcementAmulet, 2)]
        [DataRow((short)261, ItemEffectType.ArmorReinforcementAmulet, 2)]
        public async Task ItemParser_TheWeaponAndArmourAmuletsDoWhatTheirDescriptionSays(short vnum, ItemEffectType effect, int uses)
        {
            CreateTestFile(Amulet(vnum, uses));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(effect, _savedItems.Single().Effect);
            Assert.AreEqual(uses, _savedItems.Single().EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_AFairyKeepsTheClassMaskOfItsData()
        {
            CreateTestFile(CreateItemData(vnum: 800, indexSubType: 3, indexItemType: 3, equipmentSlot: 10, typeClass: 0,
                data: "1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual((byte)0, _savedItems.Single().Class);
        }

        [TestMethod]
        public async Task ItemParser_AmuletVNumsOverrideEffectAndEffectValue()
        {
            var content = Amulet(282, 3) + "\n#========================================================\n" +
                          CreateItemData(vnum: 180) + "\n#========================================================\n" +
                          CreateItemData(vnum: 181);
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(3, _savedItems.Count);
            var v282 = _savedItems.First(i => i.VNum == 282);
            var v180 = _savedItems.First(i => i.VNum == 180);
            var v181 = _savedItems.First(i => i.VNum == 181);
            Assert.AreEqual(ItemEffectType.RedAmulet, v282.Effect);
            Assert.AreEqual(3, v282.EffectValue);
            Assert.AreEqual(ItemEffectType.AttackAmulet, v180.Effect);
            Assert.AreEqual(ItemEffectType.DefenseAmulet, v181.Effect);
        }

        [TestMethod]
        public async Task ItemParser_EventAmuletsBetLikeTheirOrdinaryCounterparts()
        {
            var content = string.Join("\n#========================================================\n",
                Amulet(8541, 3), Amulet(8542, 3), Amulet(8543, 3), Amulet(8544, 3));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemEffectType.RedAmulet, _savedItems.Single(i => i.VNum == 8541).Effect);
            Assert.AreEqual(ItemEffectType.BlueAmulet, _savedItems.Single(i => i.VNum == 8542).Effect);
            Assert.AreEqual(ItemEffectType.RandomHeroic, _savedItems.Single(i => i.VNum == 8543).Effect);
            Assert.AreEqual(ItemEffectType.Heroic, _savedItems.Single(i => i.VNum == 8544).Effect);
            Assert.IsTrue(_savedItems.All(i => i.EffectValue == 3));
        }

        [TestMethod]
        public async Task ItemParser_WeakenedFernonsCursedAmuletProtectsChampionGearOnce()
        {
            CreateTestFile(Amulet(4574, 1));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var amulet = _savedItems.Single(i => i.VNum == 4574);
            Assert.AreEqual(ItemEffectType.HeroicProtectionAmulet, amulet.Effect);
            Assert.AreEqual(1, amulet.EffectValue);
            Assert.IsFalse(amulet.OnlyForBoundItems);
        }

        [TestMethod]
        public async Task ItemParser_OnlyTheRandomChampionAmuletsAndScrollsRollShellOptions()
        {
            CreateTestFile(string.Join("\n#========================================================\n",
                new[] { 4261, 4262, 4263, 4264, 8543, 8544, 13789, 13802, 13814, 13839 }.Select(vnum => CreateItemData(vnum: (short)vnum))));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new short[] { 4261, 4262, 8543, 13789, 13802 },
                _savedItems.Where(i => i.RollsShellOptions).Select(i => i.VNum).ToList());
        }

        [TestMethod]
        public async Task ItemParser_OnlyTheEventAmuletsAndScrollsAreLimitedToBoundItems()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 8541), CreateItemData(vnum: 8542), CreateItemData(vnum: 8543),
                CreateItemData(vnum: 8544), CreateItemData(vnum: 282), CreateItemData(vnum: 4264),
                CreateItemData(vnum: 1218), CreateItemData(vnum: 9458), CreateItemData(vnum: 9459),
                CreateItemData(vnum: 9460), CreateItemData(vnum: 9461), CreateItemData(vnum: 9463));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            CollectionAssert.AreEquivalent(new short[] { 8541, 8542, 8543, 8544, 9458, 9459, 9460, 9461 },
                _savedItems.Where(i => i.OnlyForBoundItems).Select(i => i.VNum).ToList());
        }

        [TestMethod]
        [DataRow(4270, 2, 15, 720)]
        [DataRow(4442, 2, 16, 720)]
        [DataRow(4176, 2, 13, 720)]
        [DataRow(8589, 3, 17, 168)]
        [DataRow(4046, 3, 11, 3)]
        public async Task ItemParser_UsageHoursGiveTheItemItsLifetime(int vnum, int category, int slot, int hours)
        {
            CreateTestFile(CreateItemData(vnum: (short)vnum, indexSubType: category, equipmentSlot: slot,
                data: $"0\t0\t1000\t0\t0\t0\t0\t0\t0\t0\t0\t{hours}\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(hours * 3600L, _savedItems.Single().ItemValidTime);
        }

        [TestMethod]
        [DataRow((short)4601, 720, 30L * 24 * 3600)]
        [DataRow((short)8467, 720, 30L * 24 * 3600)]
        [DataRow((short)8460, 720, 0L)]
        [DataRow((short)4602, 0, 0L)]
        public async Task ItemParser_OnlyTheThirtyDayHoneybeeShadesRunOut(short vnum, int hours, long seconds)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexSubType: 2, equipmentSlot: 9,
                data: $"20\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t{hours}\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(seconds, _savedItems.Single().ItemValidTime);
        }

        [TestMethod]
        [DataRow((short)4340, 24)]
        [DataRow((short)8307, 72)]
        [DataRow((short)4342, 168)]
        public async Task ItemParser_AMagicSpeedBoosterIsASpeedBoosterWithAUsageTime(short vnum, int hours)
        {
            CreateTestFile(CreateItemData(vnum: vnum, indexType: 4, indexSubType: 5, indexItemType: 7, equipmentSlot: 10,
                data: $"888\t6\t{hours}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var booster = _savedItems.Single();
            Assert.AreEqual((ItemEffectType.SpeedBooster, hours * 3600L), (booster.Effect, booster.ItemValidTime));
            Assert.AreEqual(336, _savedBCards.Single(b => b.ItemVNum == vnum).SecondData);
        }

        [TestMethod]
        public async Task ItemParser_AMaskKeepsNoLifetimeFromItsTwelfthDataColumn()
        {
            CreateTestFile(CreateItemData(vnum: 207, indexSubType: 2, equipmentSlot: 9,
                data: "5\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t1\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(0, _savedItems.Single().ItemValidTime);
        }

        [TestMethod]
        public async Task ItemParser_VNumRange4101to4105OverridesEquipmentSlotToMainWeapon()
        {
            var content = CreateItemData(vnum: 4101, indexType: 4, equipmentSlot: 10) + "\n#========================================================\n" +
                          CreateItemData(vnum: 4105, indexType: 4, equipmentSlot: 11);
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(2, _savedItems.Count);
            foreach (var item in _savedItems)
            {
                Assert.AreEqual(EquipmentType.MainWeapon, item.EquipmentSlot);
            }
        }

        [TestMethod]
        public async Task ItemParser_ConsumableLevelMinimumFallbackIsZeroEvenWhenDataHasValue()
        {
            var content = CreateItemData(
                vnum: 3,
                indexType: 9,
                indexSubType: 0,
                indexItemType: 0,
                equipmentSlot: -1,
                data: "0\t0\t99\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0");
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(1, _savedItems.Count);
            Assert.AreEqual(0, _savedItems[0].LevelMinimum);
        }

        // Cellons (vnum 1017-1026) are upgrade materials whose option tier sits in the third
        // DATA value; without it every cellon looks like tier 0 and can never be applied.
        [TestMethod]
        public async Task ItemParser_CellonTierIsReadFromData()
        {
            CreateTestFile(CreateItemData(
                vnum: 1022,
                price: 3000,
                indexType: 1,
                indexSubType: 1,
                indexItemType: 0,
                equipmentSlot: 0,
                data: "100\t0\t6\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemType.Upgrade, _savedItems[0].ItemType);
            Assert.AreEqual(6, _savedItems[0].EffectValue);
        }

        [TestMethod]
        public async Task ItemParser_OtherUpgradeMaterialsKeepNoEffectValue()
        {
            CreateTestFile(CreateItemData(
                vnum: 1014,
                indexType: 1,
                indexSubType: 1,
                indexItemType: 0,
                equipmentSlot: 0));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(ItemType.Upgrade, _savedItems[0].ItemType);
            Assert.AreEqual(0, _savedItems[0].EffectValue);
        }

        // A jewel declares how many options it holds and the strongest tier it accepts.
        [TestMethod]
        public async Task ItemParser_JewelDeclaresItsCellonCapacity()
        {
            CreateTestFile(CreateItemData(
                vnum: 303,
                indexType: 0,
                indexSubType: 3,
                indexItemType: 0,
                equipmentSlot: (int)EquipmentType.Necklace,
                data: "62\t6\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(6, _savedItems[0].MaxCellonLvl);
            Assert.AreEqual(2, _savedItems[0].MaxCellon);
        }

        [TestMethod]
        public async Task ItemParser_SpecialPotionsHealAndCleanseAsTheirTextSays()
        {
            const string data = "151\t0\t{0}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0";
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 5904, indexType: 1, indexSubType: 4, data: string.Format(data, 4)),
                CreateItemData(vnum: 1120, indexType: 1, indexSubType: 4, data: string.Format(data, 3)),
                CreateItemData(vnum: 1119, indexType: 1, indexSubType: 4, data: string.Format(data, 2)),
                CreateItemData(vnum: 1118, indexType: 1, indexSubType: 4, data: string.Format(data, 1)));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var dinner = _savedItems.Single(i => i.VNum == 5904);
            Assert.AreEqual(100, dinner.EffectValue);
            Assert.AreEqual(20, dinner.RestoresPercent);
            Assert.AreEqual(3, dinner.RemovesDebuffsUpToLevel);
            var large = _savedItems.Single(i => i.VNum == 1120);
            Assert.AreEqual(180000, large.EffectValue);
            Assert.AreEqual(byte.MaxValue, large.RemovesDebuffsUpToLevel);
            Assert.AreEqual((true, true), (large.RestoresAllHp, large.RestoresAllMp));
            var medium = _savedItems.Single(i => i.VNum == 1119);
            Assert.AreEqual((true, true, (byte)0), (medium.RestoresAllHp, medium.RestoresAllMp, medium.RemovesDebuffsUpToLevel));
            var small = _savedItems.Single(i => i.VNum == 1118);
            Assert.AreEqual((true, false, (byte)0), (small.RestoresAllHp, small.RestoresAllMp, small.RemovesDebuffsUpToLevel));
            Assert.AreEqual((false, false), (dinner.RestoresAllHp, dinner.RestoresAllMp));
        }

        [TestMethod]
        public async Task ItemParser_MaterialsThatStandForAnyShellNameTheRaritiesTheyAccept()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 8761, indexType: 6, indexSubType: 2),
                CreateItemData(vnum: 565, indexType: 6, indexSubType: 0));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var anyShell = _savedItems.Single(i => i.VNum == 8761);
            Assert.AreEqual((4, 5), (anyShell.AnyShellMinimumRarity, anyShell.AnyShellMaximumRarity));
            var shell = _savedItems.Single(i => i.VNum == 565);
            Assert.AreEqual((0, 0), (shell.AnyShellMinimumRarity, shell.AnyShellMaximumRarity));
        }

        [TestMethod]
        public async Task ItemParser_LuiniaOfRestorationHealsTheNpcsWithinSixCells()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 2127, indexType: 2, indexSubType: 4, data: "12\t0\t800\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 2126, indexType: 2, indexSubType: 4));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var restoration = _savedItems.Single(i => i.VNum == 2127);
            Assert.AreEqual(800, restoration.EffectValue);
            Assert.AreEqual(6, restoration.HealsNpcsWithin);
            Assert.AreEqual(0, _savedItems.Single(i => i.VNum == 2126).HealsNpcsWithin);
        }

        [TestMethod]
        public async Task ItemParser_FamilyManagerExtensionsHaveNoUseEffect()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 9694, indexType: 1, indexSubType: 4, data: "2\t0\t4\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 9695, indexType: 1, indexSubType: 4, data: "7\t9694\t4\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 13517, indexType: 1, indexSubType: 4, data: "20\t9695\t4\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 5999, indexType: 1, indexSubType: 4, data: "20\t0\t4\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            foreach (var vnum in new short[] { 9694, 9695, 13517 })
            {
                var extension = _savedItems.Single(i => i.VNum == vnum);
                Assert.AreEqual((ItemEffectType.NoEffect, 0), (extension.Effect, extension.EffectValue));
            }

            Assert.AreEqual(ItemEffectType.ApplyCard, _savedItems.Single(i => i.VNum == 5999).Effect);
        }

        [TestMethod]
        [DataRow((short)2290, (short)10034, 400)]
        [DataRow((short)2291, (short)10035, 1500)]
        [DataRow((short)2309, (short)10046, 1000)]
        public async Task ItemParser_FruitMealsKeepTheirSpecialistPoints(short vnum, short copy, int points)
        {
            var data = $"0\t0\t0\t0\t{points}\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0";
            CreateTestFile(string.Join("\n#========================================================\n",
                CreateItemData(vnum: vnum, indexType: 2, indexSubType: 1, data: data),
                CreateItemData(vnum: copy, indexType: 10, indexSubType: 1, data: data)));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(2, _savedItems.Count);
            foreach (var meal in _savedItems)
            {
                Assert.AreEqual((ItemType.Food, (short)0, (short)0, points), (meal.ItemType, meal.Hp, meal.Mp, meal.EffectValue));
            }
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(0)]
        public async Task ItemParser_ACookedDishRestoresNothingByItself(int recipeValue)
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 2486, indexType: 2, indexSubType: 1, data: $"0\t0\t{recipeValue}\t5\t1\t0\t0\t50\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 2020, indexType: 2, indexSubType: 1, data: "400\t0\t20\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var dish = _savedItems.Single(i => i.VNum == 2486);
            Assert.AreEqual((ItemType.Food, (short)0, (short)0, 0), (dish.ItemType, dish.Hp, dish.Mp, dish.EffectValue));
            var pizza = _savedItems.Single(i => i.VNum == 2020);
            Assert.AreEqual(((short)400, (short)20), (pizza.Hp, pizza.Mp));
        }

        [TestMethod]
        public async Task ItemParser_AnEventItemsTargetFlagIsNotItsEffectValue()
        {
            CreateTestFile(CreateItemData(vnum: 1125, indexType: 1, indexSubType: 6, data: "0\t0\t0\t0\t0\t1\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var bell = _savedItems.Single();
            Assert.AreEqual((ItemType.Event, 0), (bell.ItemType, bell.EffectValue));
        }

        [TestMethod]
        public async Task ItemParser_OnlyANosMateBeadReadsALevelFromItsThirdColumn()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 335, indexType: 0, indexSubType: 5, indexItemType: 1, data: "1\t417\t53\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 4342, indexType: 4, indexSubType: 5, indexItemType: 7, data: "888\t6\t168\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            Assert.AreEqual(53, _savedItems.Single(i => i.VNum == 335).LevelMinimum);
            Assert.AreEqual(0, _savedItems.Single(i => i.VNum == 4342).LevelMinimum);
        }

        [TestMethod]
        public async Task ItemParser_AHairWaxIsForOneGenderAndNoAdventurer()
        {
            var content = string.Join("\n#========================================================\n",
                CreateItemData(vnum: 2130, indexType: 2, indexSubType: 4, data: "11\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 2161, indexType: 2, indexSubType: 4, data: "11\t0\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"),
                CreateItemData(vnum: 2537, indexType: 2, indexSubType: 4, data: "11\t0\t11\t2\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0"));
            CreateTestFile(content);

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var limits = _savedItems.ToDictionary(i => i.VNum, i => (i.Class, i.Sex));
            Assert.AreEqual(((byte)0, (byte)0), limits[2130]);
            Assert.AreEqual(((byte)0b11110, (byte)0), limits[2161]);
            Assert.AreEqual(((byte)0b11110, (byte)2), limits[2537]);
        }

        [TestMethod]
        public async Task ItemParser_AnItemWithNoEffectOrCardOfItsOwnGetsBoth()
        {
            const string empty = "0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0";
            CreateTestFile(string.Join("\n#========================================================\n",
                CreateItemData(vnum: 5370, indexType: 1, indexSubType: 4, data: empty),
                CreateItemData(vnum: 5936, indexType: 1, indexSubType: 4, data: empty)));

            var parser = new ItemParser(_itemDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ParseAsync(_tempFolder);

            var fairyPotion = _savedItems.Single(i => i.VNum == 5370);
            Assert.AreEqual((ItemEffectType.TimedCard, false), (fairyPotion.Effect, fairyPotion.OnlyInTalentArena));
            Assert.AreEqual(393, _savedBCards.Single(b => b.ItemVNum == 5370).SecondData);
            Assert.IsTrue(_savedItems.Single(i => i.VNum == 5936).OnlyInTalentArena);
        }
    }
}
