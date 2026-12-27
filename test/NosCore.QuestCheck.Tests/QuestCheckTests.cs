//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.QuestCheck.Tests
{
    [TestClass]
    public class QuestCheckTests
    {
        private static readonly QuestRules Rules = new(new QuestWorld(Creatures: [24, 333], Items: [1012, 2027], ProducedItems: [2027], Fish: [10401],
            TimeSpaces: [1], Raids: [0]));

        [TestMethod]
        [DataRow(QuestType.Hunt, 24, 10)]
        [DataRow(QuestType.Dialog1, 333, null)]
        [DataRow(QuestType.Brings, 1012, 333)]
        [DataRow(QuestType.Required, 333, 1012)]
        [DataRow(QuestType.CollectMapEntity, 333, 1012)]
        [DataRow(QuestType.Product, 2027, 1)]
        [DataRow(QuestType.CatchBiggestFish, 20, 10401)]
        [DataRow(QuestType.TimesSpace, 1, null)]
        [DataRow(QuestType.WinRaid, 0, 1)]
        [DataRow(QuestType.GoTo, -1, -1)]
        public void AQuestWhoseWantsExistIsNotListed(QuestType type, int first, int? second)
        {
            Assert.AreEqual(0, Rules.BlockersOf(Quest(1, type, first, second)).Count);
        }

        [TestMethod]
        [DataRow(QuestType.Hunt, 25, 10, Missing.Monster, 25)]
        [DataRow(QuestType.Collect, 25, 1012, Missing.Monster, 25)]
        [DataRow(QuestType.CatchBiggestFish, 20, 1012, Missing.Item, 1012)]
        [DataRow(QuestType.Dialog2, 25, null, Missing.Npc, 25)]
        [DataRow(QuestType.Brings, 1012, 25, Missing.Npc, 25)]
        [DataRow(QuestType.Brings, 1013, 333, Missing.Item, 1013)]
        [DataRow(QuestType.Needed, 333, 1013, Missing.Item, 1013)]
        [DataRow(QuestType.SpecialCollect, 1013, 1, Missing.Item, 1013)]
        [DataRow(QuestType.Product, 1012, 1, Missing.Recipe, 1012)]
        [DataRow(QuestType.TimesSpace, 2, null, Missing.TimeSpace, 2)]
        [DataRow(QuestType.WinRaid, 9, 1, Missing.Raid, 9)]
        [DataRow(QuestType.TrainPet, 1, 1, Missing.Rule, (int)QuestType.TrainPet)]
        public void WhatAQuestLacksIsNamed(QuestType type, int first, int? second, Missing kind, int vNum)
        {
            Assert.AreEqual(new Blocker(kind, vNum), Rules.BlockersOf(Quest(1, type, first, second)).Single());
        }

        [TestMethod]
        public void ASpecialCollectQuestWithADropChanceNeedsNoOtherSource()
        {
            var objective = new QuestObjectiveDto { FirstData = 1013, FourthData = 300 };

            Assert.AreEqual(0, Rules.BlockersOf(new CheckedQuest(1, "Quest 1", QuestType.SpecialCollect, 1, [], [objective])).Count);
        }

        [TestMethod]
        public void TheReportCountsTheQuestsHeldUp()
        {
            var report = Report.Write(
                [Quest(1, QuestType.Hunt, 24, 1, next: 2), Quest(2, QuestType.TimesSpace, 2, 1, next: 3), Quest(3, QuestType.Hunt, 24, 1, next: 4), Quest(4, QuestType.Hunt, 24, 1)],
                Rules, new Dictionary<(Missing, int), string> { [(Missing.TimeSpace, 2)] = "Secret^Lab" });

            StringAssert.Contains(report, "1 of 4 quests ask for something that is missing, and 2 more follow one of them.");
            StringAssert.Contains(report, "| 2 Secret Lab | 1 | 2 Quest 2 | 2 |");
        }

        [TestMethod]
        public void ACreatureThePacketTraceLacksIsListedButNotCounted()
        {
            var report = Report.Write([Quest(1, QuestType.Hunt, 25, 1, next: 2), Quest(2, QuestType.Hunt, 24, 1)],
                Rules, new Dictionary<(Missing, int), string> { [(Missing.Monster, 25)] = "Kenko^Spy" });

            StringAssert.Contains(report, "0 of 2 quests ask for something that is missing, and 0 more follow one of them.");
            StringAssert.Contains(report, "| 25 Kenko Spy | 1 | 1 Quest 1 | 1 |");
        }

        [TestMethod]
        public void ARaidQuestNeedsTheNpcWhoAsksForIt()
        {
            var objective = new QuestObjectiveDto { FirstData = 0, SecondData = 1, ThirdData = 25 };

            Assert.AreEqual(new Blocker(Missing.Npc, 25),
                Rules.BlockersOf(new CheckedQuest(1, "Quest 1", QuestType.WinRaid, 1, [], [objective])).Single());
        }

        [TestMethod]
        public void AnItemOnlyCountsWhenAllItTakesCanBeHad()
        {
            var world = new QuestWorld(Creatures: [], Items: [1], ProducedItems: [], Fish: [], TimeSpaces: [], Raids: []);

            var items = world.With([new ItemSource(4, [2, 3]), new ItemSource(2, [1]), new ItemSource(3, [2]), new ItemSource(6, [1, 5])]).Items;

            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4 }, items.ToArray());
        }

        [TestMethod]
        public void ARoomOrACreatureOfAScriptIsNoItem()
        {
            const string script = """
                const short Guard = 2555;
                const short Ticket = 5511;
                var hall = BossRoom(2602, 0, 1);
                hall.Spawn(Pack(Guard, (77, 235))).Spawn(Monster(2504).Boss());
                Reward(9845, 1);
                """;

            var items = QuestWorld.ItemNumbers(script).ToHashSet();

            Assert.IsFalse(items.Overlaps([2555, 2602, 2504]));
            Assert.IsTrue(items.IsSupersetOf([5511, 9845]));
        }

        private static CheckedQuest Quest(short id, QuestType type, int first, int? second, params short[] next) =>
            new(id, $"Quest {id}", type, 1, next, [new QuestObjectiveDto { FirstData = first, SecondData = second, ThirdData = type == QuestType.WinRaid ? 333 : 1 }]);
    }
}
