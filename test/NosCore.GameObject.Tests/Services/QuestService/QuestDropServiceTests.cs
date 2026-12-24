//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class QuestDropServiceTests
    {
        private const short QuestItem = 1013;
        private const short MonsterVNum = 25;
        private TestWorld World;
        private ClientSession Session;
        private readonly NpcMonsterDto Monster = new() { NpcMonsterVNum = MonsterVNum, Level = 5 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
        }

        private CharacterQuest Collect(short monster, int amount, int chance, QuestType type = QuestType.Collect,
            ClientSession? collector = null)
        {
            var quest = new CharacterQuest
            {
                QuestId = 1600,
                Quest = new Quest
                {
                    QuestId = 1600, QuestType = type,
                    QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = 1600, FirstData = monster, SecondData = QuestItem, ThirdData = amount, FourthData = chance }],
                },
            };
            (collector ?? Session).Character.Quests.TryAdd(Guid.NewGuid(), quest);
            return quest;
        }

        private List<short> Roll(byte? timeSpaceId = null) =>
            World.Create<QuestDropService>().RollDrops([Session.Character], Monster, 1, timeSpaceId)
                .Select(d => d.VNum).ToList();

        private async Task<ClientSession> APartyMemberAsync()
        {
            var member = await World.CreateSessionAsync();
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            Session.Character.JoinGroup(party);
            member.Character.JoinGroup(party);
            return member;
        }

        [TestMethod]
        public void TheNamedMonsterDropsTheItemOfAnActiveCollectQuest()
        {
            Collect(MonsterVNum, 2, chance: 1000);

            CollectionAssert.AreEqual(new[] { QuestItem }, Roll().ToArray());
        }

        [TestMethod]
        public void AnotherMonsterDropsNothing()
        {
            Collect(26, 2, chance: 1000);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        public void AChanceOfZeroNeverDrops()
        {
            Collect(MonsterVNum, 2, chance: 0);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        public void AnItemGoesOnFallingOnceItsOwnCountIsFull()
        {
            var quest = Collect(MonsterVNum, 2, chance: 1000);
            quest.ObjectiveProgress[quest.Quest.QuestObjectives[0].QuestObjectiveId] = 2;

            CollectionAssert.AreEqual(new[] { QuestItem }, Roll().ToArray());
        }

        [TestMethod]
        public void AFinishedQuestDropsNothing()
        {
            Collect(MonsterVNum, 2, chance: 1000).CompletedOn = NodaTime.Instant.FromUnixTimeSeconds(1);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        [DataRow(QuestType.Collect, true)]
        [DataRow(QuestType.CollectInRaid, true)]
        [DataRow(QuestType.Hunt, false)]
        public void AnOpenCollectQuestLeavesOutTheMonstersOwnDropOfItsItem(QuestType type, bool replaced)
        {
            var quest = Collect(MonsterVNum, 2, chance: 1000, type);

            Assert.AreEqual(replaced, World.Create<QuestDropService>().ReplacesLoot([Session.Character], Monster, QuestItem));
            Assert.IsFalse(World.Create<QuestDropService>().ReplacesLoot([Session.Character], Monster, QuestItem + 1));
            quest.CompletedOn = NodaTime.Instant.FromUnixTimeSeconds(1);
            Assert.IsFalse(World.Create<QuestDropService>().ReplacesLoot([Session.Character], Monster, QuestItem));
        }

        [TestMethod]
        [DataRow(99, 1)]
        [DataRow(100, 0)]
        public void ARaidCollectQuestDropsOnOneKillInTen(int rolled, int dropped)
        {
            World.Random.Setup(r => r.Next(0, 1000)).Returns(rolled);
            Collect(MonsterVNum, 50, chance: 50, QuestType.CollectInRaid);

            Assert.AreEqual(dropped, Roll().Count);
        }

        [TestMethod]
        public void ARaidCollectQuestStopsDroppingOnceItIsDone()
        {
            Collect(MonsterVNum, 2, chance: 2, QuestType.CollectInRaid).ObjectivesCompletedOn = NodaTime.Instant.FromUnixTimeSeconds(1);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        public void AHuntQuestDropsNothing()
        {
            Collect(MonsterVNum, 2, chance: 1000, QuestType.Hunt);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        public void AnyMonsterOfTheNamedTimeSpaceDropsTheItemOfATimeSpaceCollectQuest()
        {
            Collect(3, 2, chance: 1000, QuestType.CollectInTs);

            CollectionAssert.AreEqual(new[] { QuestItem }, Roll(timeSpaceId: 3).ToArray());
        }

        [TestMethod]
        public void AnotherTimeSpaceDropsNothingForATimeSpaceCollectQuest()
        {
            Collect(3, 2, chance: 1000, QuestType.CollectInTs);

            Assert.AreEqual(0, Roll(timeSpaceId: 4).Count);
        }

        [TestMethod]
        public void AMonsterOutsideATimeSpaceDropsNothingForATimeSpaceCollectQuest()
        {
            Collect(MonsterVNum, 2, chance: 1000, QuestType.CollectInTs);

            Assert.AreEqual(0, Roll().Count);
        }

        [TestMethod]
        public void ATimeSpaceCollectQuestStopsDroppingOnceItIsDone()
        {
            Collect(3, 2, chance: 1000, QuestType.CollectInTs).ObjectivesCompletedOn = NodaTime.Instant.FromUnixTimeSeconds(1);

            Assert.AreEqual(0, Roll(timeSpaceId: 3).Count);
        }

        [TestMethod]
        [DataRow(14, 1)]
        [DataRow(15, 0)]
        public void MonstersOfThePlayersLevelDropASpecialCollectQuestsItem(int playerLevel, int dropped)
        {
            Session.Character.Level = (byte)playerLevel;
            SpecialCollect(chance: 1000);

            Assert.AreEqual(dropped, Roll().Count(vNum => vNum == QuestItem));
        }

        [TestMethod]
        public void ASpecialCollectQuestWithoutAChanceDropsNothing()
        {
            Session.Character.Level = Monster.Level;
            SpecialCollect(chance: null);

            Assert.AreEqual(0, Roll().Count);
        }

        private void SpecialCollect(int? chance) => Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
        {
            QuestId = 2014,
            Quest = new Quest
            {
                QuestId = 2014, QuestType = QuestType.SpecialCollect,
                QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = 2014, FirstData = QuestItem, SecondData = 100, ThirdData = 100, FourthData = chance }],
            },
        });

        [TestMethod]
        [DataRow(QuestType.Collect)]
        [DataRow(QuestType.CollectInRaid)]
        public async Task EachPartyMemberCollectingAnItemRollsForOne(QuestType type)
        {
            var member = await APartyMemberAsync();
            Collect(MonsterVNum, 2, chance: 1000, type);
            Collect(MonsterVNum, 5, chance: 1000, type, member);

            var drops = World.Create<QuestDropService>().RollDrops([Session.Character, member.Character], Monster, 1, null);

            Assert.AreEqual(2, drops.Count);
        }
    }
}
