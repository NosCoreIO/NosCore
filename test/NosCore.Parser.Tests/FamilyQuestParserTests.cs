//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class FamilyQuestParserTests
    {
        private readonly TempFolder _folder = new();
        private readonly List<FamilyQuestDto> _saved = new();
        private FamilyQuestParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var dao = DaoMock.Create<FamilyQuestDto, short>();
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<FamilyQuestDto>>()))
                .Callback<IEnumerable<FamilyQuestDto>>(rows => _saved.AddRange(rows))
                .ReturnsAsync(true);
            _parser = new FamilyQuestParser(dao.Object, NullLoggerFactory.Instance,
                TestLocalizers.Log);
        }

        [TestCleanup]
        public void Cleanup() => _folder.Dispose();

        private static string Quest(short id, string vnumTail, int level = -1, string data = "-1\t-1",
            string prize = "-1\t-1\t-1\t-1", int link = -1) =>
            "BEGIN\r\n" +
            $"VNUM\t{id}\t{vnumTail}\r\n" +
            $"LEVEL\t{level}\t-1\r\n" +
            "TITLE\tQuest\r\n" +
            "DESC\tQuest\r\n" +
            "TALK\t-1\t-1\t0\t0\r\n" +
            "TARGET\t-1\t-1\t-1\r\n" +
            $"DATA\t{data}\t-1\t-1\r\n" +
            $"PRIZE\t{prize}\r\n" +
            $"LINK\t{link}\r\n" +
            "END";

        private Task ParseAsync(params string[] quests)
        {
            File.WriteAllText(Path.Combine(_folder, "quest.dat"), string.Join("\r\n", quests));
            return _parser.InsertFamilyQuestsAsync(_folder);
        }

        [TestMethod]
        public async Task OnlyFamilyQuestRangesAreStored()
        {
            await ParseAsync(
                Quest(1, "-1\t0\t1\t4\t0"),
                Quest(9000, "-1\t0\t1\t4\t0"),
                Quest(9200, "-1\t0\t1\t4\t0"),
                Quest(9400, "-1\t1\t0\t0\t0"),
                Quest(9500, "-1\t1\t0\t0\t0"));

            CollectionAssert.AreEquivalent(new short[] { 9000, 9400 }, _saved.Select(q => q.QuestId).ToList());
        }

        [TestMethod]
        public async Task ADailyInstantCombatMissionIsReadWithItsTargetAndExperience()
        {
            await ParseAsync(Quest(9001, "9701\t0\t1\t4\t0", level: 3, data: "5\t-1", prize: "9717\t9723\t-1\t-1"));

            var quest = _saved.Single();
            Assert.AreEqual((short)9701, quest.NameItemVNum);
            Assert.AreEqual(FamilyQuestKind.Mission, quest.Kind);
            Assert.AreEqual(FamilyQuestObjective.InstantCombat, quest.Objective);
            Assert.AreEqual((byte)3, quest.FamilyLevelMinimum);
            Assert.AreEqual(5, quest.Target);
            Assert.AreEqual(11000, quest.Experience);
            Assert.IsTrue(quest.ResetsDaily);
            Assert.IsFalse(quest.OncePerMemberPerDay);
        }

        [TestMethod]
        public async Task TheMissionsOfTheMonthsFirstFamiliesAreRead()
        {
            await ParseAsync(Quest(9000, "9600\t0\t0\t0\t0", level: 6, data: "1\t-1", prize: "9675\t-1\t-1\t-1"),
                Quest(9002, "9602\t0\t0\t2\t0"), Quest(9003, "9603\t0\t0\t3\t0"));

            CollectionAssert.AreEqual(new FamilyQuestObjective?[]
            {
                FamilyQuestObjective.MonthlyExperienceRanking, FamilyQuestObjective.MonthlyAngelRanking, FamilyQuestObjective.MonthlyDemonRanking
            }, _saved.OrderBy(s => s.QuestId).Select(s => s.Objective).ToList());
            Assert.IsFalse(_saved.Any(s => s.ResetsDaily));
        }

        [TestMethod]
        public async Task ARaidMissionCountsEachMemberOncePerDay()
        {
            await ParseAsync(Quest(9007, "-1\t0\t1\t3\t0"));

            var quest = _saved.Single();
            Assert.AreEqual(FamilyQuestObjective.Raid, quest.Objective);
            Assert.IsTrue(quest.OncePerMemberPerDay);
        }

        [TestMethod]
        public async Task RainbowBattleMissionsAndAchievementsCountCompletedAndWonBattles()
        {
            await ParseAsync(
                Quest(9004, "9604\t0\t1\t0\t-1", data: "10\t-1"),
                Quest(9005, "9605\t0\t1\t1\t-1", data: "5\t-1"),
                Quest(9042, "9642\t1\t1\t0\t-1", data: "10\t4"),
                Quest(9047, "9647\t1\t1\t1\t-1", data: "5\t9"));

            var quests = _saved.ToDictionary(q => q.QuestId);
            Assert.AreEqual(FamilyQuestObjective.RainbowBattle, quests[9004].Objective);
            Assert.AreEqual(FamilyQuestObjective.RainbowBattleWon, quests[9005].Objective);
            Assert.AreEqual(FamilyQuestObjective.RainbowBattle, quests[9042].Objective);
            Assert.AreEqual(FamilyQuestObjective.RainbowBattleWon, quests[9047].Objective);
            Assert.IsTrue(quests[9004].ResetsDaily);
            Assert.IsFalse(quests[9004].OncePerMemberPerDay);
            Assert.IsFalse(quests[9042].ResetsDaily);
        }

        [TestMethod]
        public async Task TheHeroicRaidWithoutLossMissionCountsEachMemberOncePerDay()
        {
            await ParseAsync(Quest(9114, "13371\t0\t1\t11\t-1", data: "1\t1"));

            var quest = _saved.Single();
            Assert.AreEqual(FamilyQuestObjective.HeroicRaidWithoutLoss, quest.Objective);
            Assert.IsTrue(quest.OncePerMemberPerDay);
        }

        [TestMethod]
        public async Task TheHeroicBossRushMissionCountsEachMemberOncePerDay()
        {
            await ParseAsync(Quest(9113, "13370\t0\t1\t10\t-1", data: "1\t1"));

            var quest = _saved.Single();
            Assert.AreEqual(FamilyQuestObjective.HeroicRaidBossInFiveMinutes, quest.Objective);
            Assert.IsTrue(quest.OncePerMemberPerDay);
        }

        [TestMethod]
        public async Task TheRaidHelperMissionCountsRaidHelpers()
        {
            await ParseAsync(Quest(9077, "9754\t0\t1\t7\t-1", data: "10\t-1"));

            var quest = _saved.Single();
            Assert.AreEqual(FamilyQuestObjective.RaidHelper, quest.Objective);
            Assert.IsFalse(quest.OncePerMemberPerDay);
        }

        [TestMethod]
        public async Task ALevelAchievementKeepsItsLinkAndParameter()
        {
            await ParseAsync(Quest(9401, "-1\t1\t0\t0\t0", data: "1\t5", link: 9400));

            var quest = _saved.Single();
            Assert.AreEqual(FamilyQuestKind.Achievement, quest.Kind);
            Assert.AreEqual(FamilyQuestObjective.FamilyLevel, quest.Objective);
            Assert.AreEqual(5, quest.Parameter);
            Assert.AreEqual((short)9400, quest.PreviousQuestId);
            Assert.IsFalse(quest.ResetsDaily);
        }

        [TestMethod]
        public async Task UnsetColumnsBecomeEmptyValues()
        {
            await ParseAsync(Quest(9402, "-1\t1\t9\t9\t0"));

            var quest = _saved.Single();
            Assert.AreEqual((short)0, quest.NameItemVNum);
            Assert.IsNull(quest.Objective);
            Assert.IsNull(quest.Parameter);
            Assert.IsNull(quest.PreviousQuestId);
            Assert.AreEqual((byte)0, quest.FamilyLevelMinimum);
            Assert.AreEqual(0, quest.Experience);
        }

        // Item.dat as the client writes it: a tab before each tag.
        private void WriteItems(params (short VNum, string Data)[] items) =>
            File.WriteAllText(Path.Combine(_folder, "Item.dat"), string.Join("\r", items.Select(item =>
                $"\tVNUM\t{item.VNum}\t0\r\tNAME\tzts1e\r\tINDEX\t1\t4\t0\t0\t7250\t-1\r\tDATA\t{item.Data}\r\tEND\r#=====")));

        [TestMethod]
        public async Task APrizeItemOnABonusLineGrantsThatBonus()
        {
            // 9116 Defeat [Hardcore] Ginseng 5000x: 750,000 FXP (13344) and Dodge Boost (Level 1) (13319).
            WriteItems((13319, "0\t0\t18\t0\t0"), (13533, "0\t0\t41\t1\t0"));
            await ParseAsync(
                Quest(9116, "13350\t1\t3\t0\t-1", prize: "13344\t13319\t-1\t-1"),
                Quest(9148, "13554\t1\t4\t1\t-1", prize: "13533\t-1\t-1\t-1"));

            var dodge = _saved.Single(q => q.QuestId == 9116);
            Assert.AreEqual(FamilyBonus.Dodge, dodge.Bonus);
            Assert.AreEqual((byte)0, dodge.BonusLevel);
            Assert.AreEqual((short)13319, dodge.BonusItemVNum);
            Assert.AreEqual(750000, dodge.Experience);
            var light = _saved.Single(q => q.QuestId == 9148);
            Assert.AreEqual(FamilyBonus.AncientLightResistance, light.Bonus);
            Assert.AreEqual((byte)1, light.BonusLevel);
        }

        [TestMethod]
        public async Task ShopUnlocksAndSoldUpgradesAreNoBonus()
        {
            // 9018 Family Level 2 Unlocked: "Family Warehouse (Level 1) - Available" (9713) has an empty DATA
            // line; a sold upgrade such as 13394 names a family level first and is not a quest prize anyway.
            WriteItems((9713, "0\t0\t0\t0\t0"), (13394, "22\t0\t11\t0\t0"));
            await ParseAsync(
                Quest(9018, "9618\t1\t0\t0\t0", prize: "9713\t-1\t-1\t-1"),
                Quest(9019, "9619\t1\t0\t0\t0", prize: "13394\t-1\t-1\t-1"));

            Assert.IsTrue(_saved.All(q => q.Bonus == null && q.BonusLevel == 0 && q.BonusItemVNum == null));
        }

        [TestMethod]
        public async Task WithoutItemDataNoQuestHasABonus()
        {
            await ParseAsync(Quest(9116, "13350\t1\t3\t0\t-1", prize: "13344\t13319\t-1\t-1"));

            Assert.IsNull(_saved.Single().Bonus);
        }

        [TestMethod]
        [DataRow((short)8999, false)]
        [DataRow((short)9000, true)]
        [DataRow((short)9199, true)]
        [DataRow((short)9200, false)]
        [DataRow((short)9399, false)]
        [DataRow((short)9400, true)]
        [DataRow((short)9499, true)]
        [DataRow((short)9500, false)]
        public void FamilyQuestRangeBoundaries(short questId, bool isFamily) =>
            Assert.AreEqual(isFamily, FamilyQuestParser.IsFamilyQuest(questId));
    }
}
