//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Parser.Parsers;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class CardParserTests
    {
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<CardDto, short>> _cardDaoMock;
        private Mock<IDao<BCardDto, int>> _bCardDaoMock;
        private readonly TempFolder _tempFolder = new();
        private List<CardDto> _savedCards;
        private List<BCardDto> _savedBCards;

        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _cardDaoMock = DaoMock.Create<CardDto, short>();
            _bCardDaoMock = DaoMock.Create<BCardDto, int>();
            _savedCards = [];
            _savedBCards = [];

            _cardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<CardDto>>()))
                .Callback<IEnumerable<CardDto>>(cards => _savedCards.AddRange(cards))
                .ReturnsAsync(true);

            _bCardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<BCardDto>>()))
                .Callback<IEnumerable<BCardDto>>(cards => _savedBCards.AddRange(cards))
                .ReturnsAsync(true);

            World = await TestWorld.CreateAsync();
            World.Inject<ILoggerFactory>(NullLoggerFactory.Instance);
            World.Inject(_logLanguageMock.Object);
            World.Inject(_cardDaoMock.Object);
            World.Inject(_bCardDaoMock.Object);
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private void CreateTestFile(string content)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "Card.dat"), content);
        }

        private static string CreateCardData(
            short cardId = 1,
            string name = "TestCard",
            byte level = 1,
            int effectId = 0,
            byte buffType = 0,
            int duration = 0,
            int delay = 0,
            short timeoutBuff = 0,
            byte timeoutBuffChance = 0,
            short group = 0)
        {
            return $"\tVNUM\t{cardId}\r\n" +
                   $"\tNAME\t{name}\r\n" +
                   $"\tGROUP\t{group}\t{level}\t0\r\n" +
                   $"\tSTYLE\t0\t{buffType}\t0\t0\r\n" +
                   $"\tEFFECT\t{effectId}\t0\r\n" +
                   $"\tTIME\t{duration}\t{delay}\r\n" +
                   "\t1ST\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\r\n" +
                   "\t2ST\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\r\n" +
                   $"\tLAST\t{timeoutBuff}\t{timeoutBuffChance}\r\n" +
                   "\tDESC\tTest Description\r\n" +
                   "END";
        }

        [TestMethod]
        public async Task CardParser_ReadsTheBuffFamilyAndWhetherTheBuffIsBad()
        {
            CreateTestFile(CreateCardData(cardId: 339, buffType: 2, group: 404));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(BuffType.Bad, _savedCards.Single().BuffType);
            Assert.AreEqual(404, _savedCards.Single().GroupId);
        }

        [TestMethod]
        public async Task CardParser_MarksTheCardsTheServerAppliesOnItsOwn()
        {
            CreateTestFile(CreateCardData(cardId: 319) + "\r\n" + CreateCardData(cardId: 169) + "\r\n" + CreateCardData(cardId: 684)
                + "\r\n" + CreateCardData(cardId: 1424) + "\r\n" + CreateCardData(cardId: 1420)
                + "\r\n" + CreateCardData(cardId: 861) + "\r\n" + CreateCardData(cardId: 862) + "\r\n" + CreateCardData(cardId: 863));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(CardTrigger.SpouseInGroup, _savedCards.Single(c => c.CardId == 319).Trigger);
            Assert.AreEqual(CardTrigger.ArenaRevival, _savedCards.Single(c => c.CardId == 169).Trigger);
            Assert.AreEqual(CardTrigger.LowLevelCharacter, _savedCards.Single(c => c.CardId == 684).Trigger);
            Assert.AreEqual(CardTrigger.FullBellyI, _savedCards.Single(c => c.CardId == 861).Trigger);
            Assert.AreEqual(CardTrigger.FullBellyII, _savedCards.Single(c => c.CardId == 862).Trigger);
            Assert.AreEqual(CardTrigger.FullBellyIII, _savedCards.Single(c => c.CardId == 863).Trigger);
            Assert.AreEqual(CardTrigger.BlowAbsorbed, _savedCards.Single(c => c.CardId == 1420).Trigger);
            var heroic = _savedCards.Single(c => c.CardId == 1424);
            Assert.AreEqual((CardTrigger.LowChampionLevelCharacter, (byte?)79), (heroic.Trigger, heroic.LastChampionLevel));
        }

        [TestMethod]
        [DataRow((short)4352, (short)2396)]
        [DataRow((short)4357, (short)2397)]
        [DataRow((short)4358, (short)2398)]
        [DataRow((short)4363, (short)2399)]
        public async Task CardParser_NamesTheHeroASynchronisationCardCallsUp(short cardId, short hero)
        {
            CreateTestFile(CreateCardData(cardId: cardId));

            await World.Create<CardParser>().InsertCardsAsync(_tempFolder);

            Assert.AreEqual(hero, _savedCards.Single().SummonedHeroVNum);
        }

        [TestMethod]
        [DataRow((short)59, (short)46, DebuffFamily.HandOfDeath)]
        [DataRow((short)37, (short)28, DebuffFamily.Blind)]
        [DataRow((short)70, (short)51, DebuffFamily.Shock)]
        public async Task CardParser_NamesTheFamilyOfAnEffectWithOneCard(short cardId, short group, DebuffFamily family)
        {
            CreateTestFile(CreateCardData(cardId: cardId, group: group));

            await World.Create<CardParser>().InsertCardsAsync(_tempFolder);

            Assert.AreEqual(family, _savedCards.Single().DebuffFamily);
        }

        [TestMethod]
        public async Task CardParser_NamesTheDebuffFamilyAndTheShellOptionOfEachCard()
        {
            CreateTestFile(CreateCardData(cardId: 190, group: 122) + "\r\n" + CreateCardData(cardId: 7, group: 4) + "\r\n"
                + CreateCardData(cardId: 5, group: 9));

            await World.Create<CardParser>().InsertCardsAsync(_tempFolder);

            var bleeding = _savedCards.Single(c => c.CardId == 190);
            Assert.AreEqual(DebuffFamily.Bleeding, bleeding.DebuffFamily);
            Assert.AreEqual(WeaponShellOptionType.Bleeding, bleeding.WeaponShellOption);
            var blackout = _savedCards.Single(c => c.CardId == 7);
            Assert.AreEqual(DebuffFamily.Blackout, blackout.DebuffFamily);
            Assert.IsNull(blackout.WeaponShellOption);
            Assert.AreEqual(DebuffFamily.None, _savedCards.Single(c => c.CardId == 5).DebuffFamily);
        }

        [TestMethod]
        public async Task CardParser_HeatResistanceLastsUpToTwoHours()
        {
            CreateTestFile(CreateCardData(cardId: 340));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(12000, _savedCards.Single().Duration);
        }

        [TestMethod]
        public async Task CardParser_TheFairyBoosterRaisesTheFairyElement()
        {
            CreateTestFile(CreateCardData(cardId: 131));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.CardId == 131);
            Assert.AreEqual(BCardEffect.IncreaseFairyElement, card.Effect());
            Assert.AreEqual(30, card.FirstData);
        }

        [TestMethod]
        [DataRow((short)36, DisplayName = "Sleep")]
        [DataRow((short)608, DisplayName = "Magical Fetters")]
        public async Task CardParser_SomeCardsEndWithTheFirstHitTaken(short cardId)
        {
            CreateTestFile(CreateCardData(cardId: cardId));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            var card = _savedBCards.Single(b => b.CardId == cardId && b.Effect() == BCardEffect.BuffEndsAfterHitCount);
            Assert.AreEqual(1, card.FirstData);
            Assert.AreEqual(cardId, card.SecondData);
        }

        [TestMethod]
        public async Task CardParser_MagicalFettersOpenTheFiveElementSkills()
        {
            CreateTestFile(CreateCardData(cardId: 608));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            CollectionAssert.AreEqual(new[] { 1191, 1192, 1193, 1194, 1195 },
                _savedBCards.Where(b => b.Effect() == BCardEffect.MeditationSkillCausingChance).Select(b => b.SecondData).ToArray());
        }

        [TestMethod]
        public async Task CardParser_GuardianAngelsBlessingDoublesNosMateExperience()
        {
            CreateTestFile(CreateCardData(cardId: 122) + "\r\n" + CreateCardData(cardId: 121));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(100, _savedCards.Single(c => c.CardId == 122).MateExperienceBonus);
            Assert.AreEqual(0, _savedCards.Single(c => c.CardId == 121).MateExperienceBonus);
        }

        [TestMethod]
        public async Task CardParser_SoulstoneBlessingRaisesSpecialistExperience()
        {
            CreateTestFile(CreateCardData(cardId: 146) + "\r\n" + CreateCardData(cardId: 121));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(50, _savedCards.Single(c => c.CardId == 146).SpecialistExperienceBonus);
            Assert.AreEqual(0, _savedCards.Single(c => c.CardId == 121).SpecialistExperienceBonus);
        }

        [TestMethod]
        public async Task CardParser_ParsesSingleCard()
        {
            var content = CreateCardData(cardId: 1, name: "Buff1", level: 5, duration: 100);
            CreateTestFile(content);

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(1, _savedCards.Count);
            Assert.AreEqual(1, _savedCards[0].CardId);
            Assert.AreEqual("Buff1", _savedCards[0].NameI18NKey);
            Assert.AreEqual(5, _savedCards[0].Level);
            Assert.AreEqual(100, _savedCards[0].Duration);
        }

        [TestMethod]
        public async Task CardParser_ParsesMultipleCards()
        {
            var content = CreateCardData(cardId: 1, name: "Buff1") + "\n#========================================================\n" +
                          CreateCardData(cardId: 2, name: "Buff2") + "\n#========================================================\n" +
                          CreateCardData(cardId: 3, name: "Buff3");
            CreateTestFile(content);

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(3, _savedCards.Count);
        }

        [TestMethod]
        public async Task CardParser_DeduplicatesByCardId()
        {
            var content = CreateCardData(cardId: 1, name: "Buff1") + "\n#========================================================\n" +
                          CreateCardData(cardId: 1, name: "Buff1Duplicate");
            CreateTestFile(content);

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(1, _savedCards.Count);
        }

        [TestMethod]
        public async Task CardParser_ParsesDelayField()
        {
            var content = CreateCardData(cardId: 1, delay: 500);
            CreateTestFile(content);

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(1, _savedCards.Count);
            Assert.AreEqual(500, _savedCards[0].Delay);
        }

        [TestMethod]
        public async Task CardParser_HandlesEmptyFile()
        {
            CreateTestFile("");

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            Assert.AreEqual(0, _savedCards.Count);
        }

        [TestMethod]
        [DataRow("-15", 4, true, false, DisplayName = "Heavy Bleeding takes 4 per level")]
        [DataRow("-3", 1, true, false, DisplayName = "The smallest scaled loss is 1 per level")]
        [DataRow("13", 3, true, false, DisplayName = "A scaled gain")]
        [DataRow("-10", 3, true, true, DisplayName = "A loss of the level divided by 3")]
        [DataRow("-32", 8, false, false, DisplayName = "A plain loss")]
        public async Task CardParser_SplitsAnEffectValueFromItsLevelFlags(string raw, int value, bool scaled, bool divided)
        {
            CreateTestFile(CreateCardData(cardId: 42).Replace(
                "\t1ST\t0\t0\t0\t0\t0\t0",
                $"\t1ST\t22\t0\t0\t1\t{raw}\t0"));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            var bCard = _savedBCards.Single(b => b.CardId == 42);
            Assert.AreEqual(value, bCard.FirstData);
            Assert.AreEqual(scaled, bCard.IsLevelScaled);
            Assert.AreEqual(divided, bCard.IsLevelDivided);
            Assert.AreEqual(raw.StartsWith('-') ? (byte)12 : (byte)11, bCard.SubType);
        }

        [TestMethod]
        public async Task CardParser_ReadsTheChanceOfEachBCard()
        {
            CreateTestFile(CreateCardData(cardId: 322).Replace(
                "\t1ST\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0",
                "\t1ST\t1\t0\t50\t0\t0\t0\t19\t0\t0\t0\t0\t0"));

            var parser = World.Create<CardParser>();
            await parser.InsertCardsAsync(_tempFolder);

            CollectionAssert.AreEqual(new byte[] { 50, 0 }, _savedBCards.Select(b => b.Chance).ToArray());
        }

        [TestMethod]
        public async Task CardParser_MarksThe2STEffectsAsSideEffects()
        {
            CreateTestFile(CreateCardData(cardId: 25, delay: 100)
                .Replace("\t1ST\t0\t0\t0\t0\t0\t0", "\t1ST\t4\t0\t0\t0\t-40\t0")
                .Replace("\t2ST\t0\t0\t0\t0\t0\t0", "\t2ST\t22\t0\t50\t0\t-19\t0"));

            var parser = new CardParser(_cardDaoMock.Object, _bCardDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.InsertCardsAsync(_tempFolder);

            CollectionAssert.AreEqual(new[] { false, true }, _savedBCards.Select(b => b.IsSideEffect).ToArray());
            Assert.AreEqual(100, _savedCards.Single().Delay);
        }

        [TestMethod]
        public async Task ParsingTheSameCardsTwiceKeepsOneCopyOfEachBCard()
        {
            CreateTestFile(CreateCardData(cardId: 121).Replace(
                "\t1ST\t0\t0\t0\t0\t0\t0",
                "\t1ST\t44\t1\t0\t0\t400\t0"));
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            NosCoreContext Context() => new NosCoreContext(options);
            var cardDao = new Dao<Database.Entities.Card, CardDto, short>(NullLogger<Dao<Database.Entities.Card, CardDto, short>>.Instance, TestLocalizers.DaoLog, Context, EntityMapper.Instance);
            var bCardDao = new Dao<Database.Entities.BCard, BCardDto, int>(NullLogger<Dao<Database.Entities.BCard, BCardDto, int>>.Instance, TestLocalizers.DaoLog, Context, EntityMapper.Instance);
            var parser = new CardParser(cardDao, bCardDao, NullLoggerFactory.Instance, _logLanguageMock.Object);

            await parser.InsertCardsAsync(_tempFolder);
            await parser.InsertCardsAsync(_tempFolder);

            var bCard = bCardDao.LoadAll().Single();
            Assert.AreEqual((short)121, bCard.CardId);
            Assert.AreEqual(100, bCard.FirstData);
        }
    }
}
