//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class QuestParserTests
    {
        private Mock<ILogLanguageLocalizer<LogLanguageKey>> _logLanguageMock;
        private Mock<IDao<QuestDto, short>> _questDaoMock;
        private Mock<IDao<QuestObjectiveDto, Guid>> _questObjectiveDaoMock;
        private Mock<IDao<QuestRewardDto, short>> _questRewardDaoMock;
        private Mock<IDao<QuestQuestRewardDto, Guid>> _questQuestRewardDaoMock;
        private Mock<IDao<QuestCardRewardDto, Guid>> _questCardRewardDaoMock;
        private Mock<IDao<CharacterQuestObjectiveDto, Guid>> _characterQuestObjectiveDaoMock;
        private readonly TempFolder _tempFolder = new();
        private List<QuestDto> _savedQuests;
        private List<QuestObjectiveDto> _savedObjectives;
        private List<QuestQuestRewardDto> _savedQuestRewards;

        [TestInitialize]
        public void Setup()
        {
            _logLanguageMock = new Mock<ILogLanguageLocalizer<LogLanguageKey>>();
            _questDaoMock = DaoMock.Create<QuestDto, short>();
            _questObjectiveDaoMock = DaoMock.Create<QuestObjectiveDto, Guid>();
            _questRewardDaoMock = DaoMock.Create<QuestRewardDto, short>();
            _questQuestRewardDaoMock = DaoMock.Create<QuestQuestRewardDto, Guid>();
            _characterQuestObjectiveDaoMock = DaoMock.Create<CharacterQuestObjectiveDto, Guid>();
            _savedQuests = [];
            _savedObjectives = [];
            _savedQuestRewards = [];

            _questDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuestDto>>()))
                .Callback<IEnumerable<QuestDto>>(quests => _savedQuests.AddRange(quests))
                .ReturnsAsync(true);

            _questObjectiveDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuestObjectiveDto>>()))
                .Callback<IEnumerable<QuestObjectiveDto>>(objectives => _savedObjectives.AddRange(objectives))
                .ReturnsAsync(true);

            _questQuestRewardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuestQuestRewardDto>>()))
                .Callback<IEnumerable<QuestQuestRewardDto>>(rewards => _savedQuestRewards.AddRange(rewards))
                .ReturnsAsync(true);

            _questCardRewardDaoMock = DaoMock.Create<QuestCardRewardDto, Guid>();
            _questCardRewardDaoMock
                .Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuestCardRewardDto>>()))
                .ReturnsAsync(true);

            _questRewardDaoMock
                .Setup(x => x.LoadAllAsync())
                .ReturnsAsync(new List<QuestRewardDto>());
        }

        [TestCleanup]
        public void Cleanup() => _tempFolder.Dispose();

        private void CreateTestFile(string content)
        {
            File.WriteAllText(Path.Combine(_tempFolder, "quest.dat"), content);
        }

        private static string CreateQuestData(
            short questId = 1,
            int questType = 1,
            bool autoFinish = false,
            short questLineId = -1,
            short? requiredQuestId = null,
            bool isSecondary = false,
            byte levelMin = 1,
            byte levelMax = 99,
            string title = "TestQuest",
            string desc = "TestDescription",
            short? targetX = null,
            short? targetY = null,
            short? targetMap = null,
            int? startDialogId = null,
            int? endDialogId = null,
            short? nextQuestId = null,
            string interim = "0\t0",
            string data = "-1\t-1\t-1\t-1")
        {
            return $"BEGIN\r\n" +
                   $"VNUM\t{questId}\t{questType}\t{(autoFinish ? "1" : "0")}\t{questLineId}\t{requiredQuestId?.ToString() ?? "-1"}\t{(isSecondary ? "1" : "-1")}\r\n" +
                   $"LEVEL\t{levelMin}\t{levelMax}\r\n" +
                   $"TITLE\t{title}\r\n" +
                   $"DESC\t{desc}\r\n" +
                   $"TALK\t{startDialogId?.ToString() ?? "-1"}\t{endDialogId?.ToString() ?? "-1"}\t{interim}\r\n" +
                   $"TARGET\t{targetX?.ToString() ?? "-1"}\t{targetY?.ToString() ?? "-1"}\t{targetMap?.ToString() ?? "-1"}\r\n" +
                   $"DATA\t{data}\r\n" +
                   $"PRIZE\t-1\t-1\t-1\t-1\r\n" +
                   $"LINK\t{nextQuestId?.ToString() ?? "-1"}\r\n" +
                   "END";
        }

        [TestMethod]
        public async Task QuestParser_ParsesSingleQuest()
        {
            var content = CreateQuestData(questId: 1, title: "FirstQuest", levelMin: 10, levelMax: 50);
            CreateTestFile(content);

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(1, _savedQuests.Count);
            Assert.AreEqual(1, _savedQuests[0].QuestId);
            Assert.AreEqual("FirstQuest", _savedQuests[0].TitleI18NKey);
            Assert.AreEqual(10, _savedQuests[0].LevelMin);
            Assert.AreEqual(50, _savedQuests[0].LevelMax);
        }

        [TestMethod]
        public async Task QuestParser_NumbersTheObjectivesInFileOrder()
        {
            CreateTestFile(CreateQuestData(questId: 1608, questType: 5)
                .Replace("DATA\t-1\t-1\t-1\t-1\r\n", "DATA\t98\t2\t2\t-1\r\nDATA\t11\t2\t2\t-1\r\nDATA\t1\t2\t2\t-1\r\n"));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            CollectionAssert.AreEqual(new[] { (98, 0), (11, 1), (1, 2) },
                _savedObjectives.Select(o => (o.FirstData, (int)o.Position)).ToArray());
        }

        [TestMethod]
        [DataRow("932\t6317", (short)932, 6317)]
        [DataRow("0\t0", null, null)]
        [DataRow("-1\t-1", null, null)]
        public async Task QuestParser_ReadsTheNpcAndDialogOfAHeldQuestsInterimTalk(string interim, short? npc, int? dialog)
        {
            CreateTestFile(CreateQuestData(questId: 2001, interim: interim));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(npc, _savedQuests.Single().InterimNpcVNum);
            Assert.AreEqual(dialog, _savedQuests.Single().InterimDialogId);
        }

        [TestMethod]
        public async Task QuestParser_TheLastPyjamaQuestPaysThePyjamaCard()
        {
            _questRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestRewardDto>
            {
                new() { QuestRewardId = -2007, RewardType = QuestRewardType.WearItem, Data = 900, Amount = 1 },
            });
            CreateTestFile(CreateQuestData(questId: 2007, questType: 12));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(-2007, _savedQuestRewards.Single(r => r.QuestId == 2007).QuestRewardId);
        }

        [TestMethod]
        public async Task QuestParser_ParsesMultipleQuests()
        {
            var content = CreateQuestData(questId: 1, title: "Quest1") + "\n#=======\n" +
                          CreateQuestData(questId: 2, title: "Quest2") + "\n#=======\n" +
                          CreateQuestData(questId: 3, title: "Quest3");
            CreateTestFile(content);

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(3, _savedQuests.Count);
        }

        [TestMethod]
        public async Task QuestParser_ParsesAutoFinishFlag()
        {
            var content = CreateQuestData(questId: 1, autoFinish: true);
            CreateTestFile(content);

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(1, _savedQuests.Count);
            Assert.IsTrue(_savedQuests[0].AutoFinish);
        }

        [TestMethod]
        public async Task QuestParser_ADailyQuestIsDaily()
        {
            CreateTestFile(CreateQuestData(questId: 7516, questLineId: 1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsTrue(_savedQuests.Single().IsDaily);
        }

        [TestMethod]
        [DataRow((short)2210)]
        [DataRow((short)2226)]
        [DataRow((short)2235)]
        [DataRow((short)7533)]
        [DataRow((short)7635)]
        [DataRow((short)7690)]
        [DataRow((short)7708)]
        public async Task QuestParser_ADailyQuestWhoseTitleDoesNotSaySoIsDaily(short questId)
        {
            CreateTestFile(CreateQuestData(questId: questId, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsTrue(_savedQuests.Single().IsDaily);
        }

        [TestMethod]
        [DataRow((short)118, false)]
        [DataRow((short)200, true)]
        [DataRow((short)867, true)]
        [DataRow((short)900, false)]
        public async Task QuestParser_AStandingHuntCanComeFromASoundFlower(short questId, bool offered)
        {
            CreateTestFile(CreateQuestData(questId: questId, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(offered, _savedQuests.Single().IsSoundFlowerOffer);
        }

        [TestMethod]
        public async Task QuestParser_AQuestOutsideAnyQuestLineIsNotDaily()
        {
            CreateTestFile(CreateQuestData(questId: 100, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsFalse(_savedQuests.Single().IsDaily);
        }

        [TestMethod]
        public async Task QuestParser_AQuestHandedOutByADialogButtonKnowsItsButton()
        {
            CreateTestFile(CreateQuestData(questId: 5515, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(NrunRunnerType.GetDailyQuestAkamurMerchantMilitaryEngineerEliminateMonsters,
                _savedQuests.Single().OfferedBy);
        }

        [TestMethod]
        [DataRow((short)5936, NrunRunnerType.GetDailyQuestChristmasEvaEnergyHugeSnowman)]
        [DataRow((short)6002, NrunRunnerType.GetQuestFreshLiverPlease)]
        [DataRow((short)6003, NrunRunnerType.GetQuestFoxysVerdict)]
        [DataRow((short)6004, NrunRunnerType.GetQuestFoxHunt)]
        [DataRow((short)7163, NrunRunnerType.GetQuestDefeatLordMelonoth)]
        [DataRow((short)7724, NrunRunnerType.GetDailyQuestReturnOfTheMelonLord)]
        [DataRow((short)7725, NrunRunnerType.GetDailyQuestLabOnAlert)]
        [DataRow((short)7547, NrunRunnerType.GetQuestThePathToTheLostCatacombs)]
        [DataRow((short)7551, NrunRunnerType.GetQuestEasterNotEnoughIngredients)]
        [DataRow((short)6500, NrunRunnerType.GetQuestCauseForTheArrival)]
        [DataRow((short)6360, NrunRunnerType.GetQuestAmoraValentinesDay)]
        [DataRow((short)6369, NrunRunnerType.GetQuestTheCursed13)]
        [DataRow((short)6370, NrunRunnerType.GetQuestTheSearchForBigfoot)]
        [DataRow((short)5930, NrunRunnerType.GetDailyQuestHalloweenTeomanTopp)]
        [DataRow((short)6077, NrunRunnerType.GetQuestMissingScout)]
        [DataRow((short)5954, NrunRunnerType.GetQuestHeroesOfFire)]
        [DataRow((short)5982, NrunRunnerType.GetQuestGlacerusTheIceCold)]
        [DataRow((short)6005, NrunRunnerType.GetQuestSomeoneWhoKnowsTheTruth)]
        [DataRow((short)6021, NrunRunnerType.GetQuestBewitchedSoldiers)]
        [DataRow((short)6087, NrunRunnerType.QuestMissingScoutOption1)]
        [DataRow((short)6111, NrunRunnerType.QuestMissingScoutOption2)]
        [DataRow((short)6134, NrunRunnerType.GetQuestBarnisSoul)]
        [DataRow((short)6242, NrunRunnerType.GetQuestJeniffer)]
        [DataRow((short)6741, NrunRunnerType.GetAct72Quest)]
        [DataRow((short)6331, NrunRunnerType.TriggerDialogHistoryMarchHare)]
        [DataRow((short)2210, NrunRunnerType.OldGetQuestChristmasEliminateMonsters)]
        [DataRow((short)2235, NrunRunnerType.OldGetQuestChristmasEliminateMonsters)]
        public async Task QuestParser_AStoryOrEventQuestKnowsTheButtonThatAcceptsIt(short questId, NrunRunnerType button)
        {
            CreateTestFile(CreateQuestData(questId: questId, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(button, _savedQuests.Single().OfferedBy);
            Assert.IsNull(_savedQuests.Single().OfferOption);
        }

        [TestMethod]
        public async Task QuestParser_AScoreQuestKnowsTheButtonOfItsLevelRange()
        {
            CreateTestFile(CreateQuestData(questId: 903, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(NrunRunnerType.GetQuestHigherTimeSpaceScore, _savedQuests.Single().OfferedBy);
            Assert.AreEqual((short)3, _savedQuests.Single().OfferOption);
        }

        [TestMethod]
        public async Task QuestParser_AQuestOfAButtonWithoutArgumentHasNoOption()
        {
            CreateTestFile(CreateQuestData(questId: 6036, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(NrunRunnerType.GetQuestGingsengDagger, _savedQuests.Single().OfferedBy);
            Assert.IsNull(_savedQuests.Single().OfferOption);
        }

        [TestMethod]
        [DataRow((short)2014, 300)]
        [DataRow((short)1736, null)]
        public async Task QuestParser_ASpecialCollectQuestWithAKnownChanceCarriesIt(short questId, int? chance)
        {
            var objectives = new List<QuestObjectiveDto>();
            _questObjectiveDaoMock.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<QuestObjectiveDto>>()))
                .Callback<IEnumerable<QuestObjectiveDto>>(objectives.AddRange).ReturnsAsync(true);
            CreateTestFile(CreateQuestData(questId: questId, questType: 2, data: "1113\t100\t100\t-1"));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(chance, objectives.Single().FourthData);
        }

        [TestMethod]
        public async Task QuestParser_AQuestNoDialogButtonHandsOutHasNoButton()
        {
            CreateTestFile(CreateQuestData(questId: 100, questLineId: -1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsNull(_savedQuests.Single().OfferedBy);
        }

        [TestMethod]
        public async Task QuestParser_ParsesNextQuestId()
        {
            var content = CreateQuestData(questId: 1, nextQuestId: 2);
            CreateTestFile(content);

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(1, _savedQuests.Count);
            Assert.AreEqual((short)2, _savedQuests[0].NextQuestId);
        }

        [TestMethod]
        public async Task QuestParser_AQuestBelongsToTheLineOfTheFirstQuestOfItsChain()
        {
            CreateTestFile(CreateQuestData(questId: 2100, nextQuestId: 2101) + "\n#=======\n" +
                           CreateQuestData(questId: 2101, nextQuestId: 2102) + "\n#=======\n" +
                           CreateQuestData(questId: 2102) + "\n#=======\n" +
                           CreateQuestData(questId: 5905));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            CollectionAssert.AreEqual(new short[] { 2100, 2100, 2100, 5905 },
                _savedQuests.OrderBy(q => q.QuestId).Select(q => q.QuestLineId).ToArray());
        }

        [TestMethod]
        public async Task QuestParser_QuestsLinkingToEachOtherStartTheirLineAtTheLowerId()
        {
            CreateTestFile(CreateQuestData(questId: 5030, nextQuestId: 5006) + "\n#=======\n" +
                           CreateQuestData(questId: 5006, nextQuestId: 5030));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsTrue(_savedQuests.All(q => q.QuestLineId == 5006));
        }

        [TestMethod]
        public async Task QuestParser_TheLineColumnNamesTheLineEvenWhenNoLinkLeadsThere()
        {
            CreateTestFile(CreateQuestData(questId: 6848, questLineId: 6848) + "\n#=======\n" +
                           CreateQuestData(questId: 6850, questLineId: 6848, requiredQuestId: 6848));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsTrue(_savedQuests.All(q => q.QuestLineId == 6848));
        }

        [TestMethod]
        public async Task QuestParser_TheStoryMarkerInTheLineColumnIsNotALine()
        {
            CreateTestFile(CreateQuestData(questId: 1, questLineId: 1, nextQuestId: 2) + "\n#=======\n" +
                           CreateQuestData(questId: 2, questLineId: 1) + "\n#=======\n" +
                           CreateQuestData(questId: 1500, questLineId: 1));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            CollectionAssert.AreEqual(new short[] { 1, 1, 1500 },
                _savedQuests.OrderBy(q => q.QuestId).Select(q => q.QuestLineId).ToArray());
        }

        [TestMethod]
        public async Task QuestParser_ALinkByClassNamesOneFollowUpPerClass()
        {
            CreateTestFile(CreateQuestData(questId: 4853).Replace("LINK\t-1", "LINK\t9999\t4854\t4866\t4878\t4890"));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            var quest = _savedQuests.Single();
            Assert.IsNull(quest.NextQuestId);
            CollectionAssert.AreEqual(new short?[] { 4854, 4866, 4878, 4890 },
                new[] { quest.SwordsmanNextQuestId, quest.ArcherNextQuestId, quest.MageNextQuestId, quest.MartialArtistNextQuestId });
        }

        [TestMethod]
        public async Task QuestParser_APlainLinkNamesNoClassFollowUp()
        {
            CreateTestFile(CreateQuestData(questId: 4852, nextQuestId: 4853));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual((short)4853, _savedQuests.Single().NextQuestId);
            Assert.IsNull(_savedQuests.Single().SwordsmanNextQuestId);
        }

        [TestMethod]
        public async Task QuestParser_ALineColumnOutOfRangeDoesNotDropTheQuest()
        {
            CreateTestFile(CreateQuestData(questId: 6568, questLineId: 4321).Replace("\t4321\t", "\t65000\t"));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual((short)6568, _savedQuests.Single().QuestLineId);
        }

        [TestMethod]
        public async Task QuestParser_ANegativeMinimumLevelDoesNotDropTheQuest()
        {
            CreateTestFile(CreateQuestData(questId: 4838).Replace("LEVEL\t1\t99", "LEVEL\t-90\t99\t2"));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual((byte)90, _savedQuests.Single().LevelMin);
        }

        [TestMethod]
        [DataRow((byte)90, (byte)88, byte.MaxValue)]
        [DataRow((byte)56, (byte)58, (byte)58)]
        [DataRow((byte)60, (byte)60, (byte)60)]
        public async Task QuestParser_AHighestLevelBelowTheLowestIsNoLimit(byte lowest, byte highest, byte stored)
        {
            CreateTestFile(CreateQuestData(questId: 4556, levelMin: lowest, levelMax: highest));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(stored, _savedQuests.Single().LevelMax);
        }

        [TestMethod]
        public async Task QuestParser_ATargetOnMapZeroIsNoTarget()
        {
            CreateTestFile(CreateQuestData(questId: 1500, targetX: 0, targetY: 0, targetMap: 0));

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.IsNull(_savedQuests[0].TargetMap);
            Assert.IsNull(_savedQuests[0].TargetX);
            Assert.IsNull(_savedQuests[0].TargetY);
        }

        [TestMethod]
        public async Task QuestParser_HandlesEmptyFile()
        {
            CreateTestFile("");

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(0, _savedQuests.Count);
        }

        [TestMethod]
        public async Task QuestParser_AReimportKeepsTheStoredObjectiveAndPrizeIds()
        {
            CreateTestFile(CreateQuestData(questId: 7).Replace("DATA\t-1\t-1\t-1\t-1", "DATA\t25\t5\t5\t-1")
                .Replace("PRIZE\t-1\t-1\t-1\t-1", "PRIZE\t4\t-1\t-1\t-1"));
            _questRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestRewardDto> { new() { QuestRewardId = 4 } });
            var objectiveId = Guid.NewGuid();
            var linkId = Guid.NewGuid();
            _questObjectiveDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestObjectiveDto>
            {
                new() { QuestObjectiveId = objectiveId, QuestId = 7, FirstData = 25, SecondData = 5, ThirdData = 5 },
            });
            _questQuestRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestQuestRewardDto>
            {
                new() { Id = linkId, QuestId = 7, QuestRewardId = 4 },
            });

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            Assert.AreEqual(objectiveId, _savedObjectives.Single().QuestObjectiveId);
            Assert.AreEqual(linkId, _savedQuestRewards.Single().Id);
        }

        [TestMethod]
        public async Task QuestParser_KeepsThePlaceOfEachPrize()
        {
            CreateTestFile(CreateQuestData(questId: 7).Replace("PRIZE\t-1\t-1\t-1\t-1", "PRIZE\t6\t4\t-1\t-1"));
            _questRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestRewardDto> { new() { QuestRewardId = 4 }, new() { QuestRewardId = 6 } });

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            CollectionAssert.AreEqual(new[] { (6, 0), (4, 1) }, _savedQuestRewards.Select(r => ((int)r.QuestRewardId, (int)r.Position)).ToArray());
        }

        [TestMethod]
        public async Task AChangedObjectiveAndPrizeReplaceTheStoredOnes()
        {
            CreateTestFile(CreateQuestData(questId: 7).Replace("DATA\t-1\t-1\t-1\t-1", "DATA\t25\t5\t5\t-1\nDATA\t26\t8\t8\t-1")
                .Replace("PRIZE\t-1\t-1\t-1\t-1", "PRIZE\t4\t-1\t-1\t-1"));
            _questRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestRewardDto> { new() { QuestRewardId = 4 } });
            var same = Guid.NewGuid();
            var changed = Guid.NewGuid();
            var gone = Guid.NewGuid();
            var progress = Guid.NewGuid();
            var oldPrize = Guid.NewGuid();
            _questObjectiveDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestObjectiveDto>
            {
                new() { QuestObjectiveId = changed, QuestId = 7, FirstData = 26, SecondData = 3, ThirdData = 3, Position = 1 },
                new() { QuestObjectiveId = gone, QuestId = 7, FirstData = 27, SecondData = 1, ThirdData = 1, Position = 2 },
                new() { QuestObjectiveId = same, QuestId = 7, FirstData = 25, SecondData = 5, ThirdData = 5 },
                new() { QuestObjectiveId = Guid.NewGuid(), QuestId = 8, FirstData = 25 },
            });
            _questQuestRewardDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<QuestQuestRewardDto>
            {
                new() { Id = oldPrize, QuestId = 7, QuestRewardId = 3 },
            });
            _characterQuestObjectiveDaoMock.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<CharacterQuestObjectiveDto>
            {
                new() { Id = progress, QuestObjectiveId = gone },
                new() { Id = Guid.NewGuid(), QuestObjectiveId = changed },
            });
            var deleted = new List<Guid>();
            RecordDeletes(_questObjectiveDaoMock, deleted);
            RecordDeletes(_questQuestRewardDaoMock, deleted);
            RecordDeletes(_characterQuestObjectiveDaoMock, deleted);

            var parser = new QuestParser(_questDaoMock.Object, _questObjectiveDaoMock.Object, _questRewardDaoMock.Object, _questQuestRewardDaoMock.Object, _questCardRewardDaoMock.Object, _characterQuestObjectiveDaoMock.Object, NullLoggerFactory.Instance, _logLanguageMock.Object);
            await parser.ImportQuestsAsync(_tempFolder);

            CollectionAssert.AreEqual(new[] { same, changed }, _savedObjectives.Select(o => o.QuestObjectiveId).ToArray());
            CollectionAssert.AreEqual(new[] { progress, gone, oldPrize }, deleted);
        }

        private static void RecordDeletes<TDto>(Mock<IDao<TDto, Guid>> dao, List<Guid> deleted) =>
            dao.Setup(x => x.TryDeleteAsync(It.IsAny<IEnumerable<Guid>>()))
                .Callback<IEnumerable<Guid>>(deleted.AddRange)
                .ReturnsAsync(new List<TDto>());
    }
}
