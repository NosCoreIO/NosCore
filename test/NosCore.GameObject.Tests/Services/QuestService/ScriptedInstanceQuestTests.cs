//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class ScriptedInstanceQuestTests
    {
        private const byte TimeSpaceId = 4;
        private const byte OtherId = 5;
        private const short RaidGiverVNum = 305;
        private const short OtherNpcVNum = 301;

        private TestWorld World;
        private ClientSession Session;
        private OnScriptedInstanceSucceededHandler Handler;
        private OnNpcTalkedHandler TalkedHandler;
        private CharacterQuest TrackedQuest;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(0);
            Session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();

            var handlers = new IQuestTypeHandler[]
            {
                World.Create<TimeSpaceQuestHandler>(),
                World.Create<WinRaidQuestHandler>(),
                World.Create<TsPointQuestHandler>(),
            };
            var questService = new GameObject.Services.QuestService.QuestService(
                new List<ScriptDto>(),
                new GameObject.Services.QuestService.QuestCatalog(new List<QuestDto>(), new List<QuestObjectiveDto>(), new NpcTalkButtonCatalog([])),
                NullLogger<GameObject.Services.QuestService.QuestService>.Instance,
                World.Clock,
                World.LogLanguageLocalizer,
                handlers,
                new Mock<IGameEventDispatcher>().Object,
                new Mock<IQuestRewardService>().Object,
                new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object);
            Handler = new OnScriptedInstanceSucceededHandler(questService, handlers);
            TalkedHandler = new OnNpcTalkedHandler(questService, handlers);
        }

        [TestMethod]
        public async Task WinningTheNamedTimeSpaceCompletesTheQuest()
        {
            await new Spec("Winning the named time-space completes a TimesSpace quest")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .Then(QuestShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningAnotherTimeSpaceIsIgnored()
        {
            await new Spec("Winning another time-space leaves a TimesSpace quest open")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, OtherId)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidWithTheSameIdDoesNotCountAsATimeSpace()
        {
            await new Spec("A raid sharing the time-space id leaves a TimesSpace quest open")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceToWinTwiceNeedsTwoWins()
        {
            await new Spec("A time-space to win twice stays open after one win and completes after the second")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 2)
                .AndAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .And(QuestShouldBeOpen)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .Then(QuestShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningARaidNobodyWaitsToHearAboutCompletesTheQuest()
        {
            await new Spec("Winning the named raid completes a WinRaid quest that names no NPC")
                .Given(CharacterHasQuest_For_Times, QuestType.WinRaid, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .Then(QuestShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidWonForAnNpcStillHasToBeToldToIt()
        {
            await new Spec("A raid won for an NPC counts at once and leaves the quest open")
                .Given(CharacterHasARaidQuestFrom_, RaidGiverVNum)
                .WhenAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .Then(TheQuestWindowShouldRead_Of_, 1, 1)
                .And(TheQuestWindowShouldShowItUnfinished)
                .And(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TellingTheNpcAboutTheRaidCompletesTheQuest()
        {
            await new Spec("Talking to the NPC after the raid completes the quest")
                .Given(CharacterHasARaidQuestFrom_, RaidGiverVNum)
                .AndAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .WhenAsync(TalkingTo_, RaidGiverVNum)
                .Then(QuestShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TellingAnotherNpcAboutTheRaidIsIgnored()
        {
            await new Spec("Talking to another NPC after the raid leaves the quest open")
                .Given(CharacterHasARaidQuestFrom_, RaidGiverVNum)
                .AndAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .WhenAsync(TalkingTo_, OtherNpcVNum)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToTheNpcBeforeTheRaidIsNotEnough()
        {
            await new Spec("Talking to the NPC before winning the raid leaves the quest open")
                .Given(CharacterHasARaidQuestFrom_, RaidGiverVNum)
                .WhenAsync(TalkingTo_, RaidGiverVNum)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceWithTheSameIdDoesNotCountAsARaid()
        {
            await new Spec("A time-space sharing the raid id leaves a WinRaid quest open")
                .Given(CharacterHasQuest_For_Times, QuestType.WinRaid, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWinIsCalledOutWithTheCount()
        {
            await new Spec("A win is called out with where the time-space objective stands")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 1)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .Then(TheChatShouldSayTheTimeSpaceIsDone_, "1/1")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheQuestWindowCountsTheWins()
        {
            await new Spec("The quest window counts the wins of a time-space to clear twice")
                .Given(CharacterHasQuest_For_Times, QuestType.TimesSpace, TimeSpaceId, 2)
                .WhenAsync(Winning_, ScriptedInstanceType.TimeSpace, TimeSpaceId)
                .Then(TheChatShouldSayTheTimeSpaceIsDone_, "1/2")
                .And(TheQuestWindowShouldRead_Of_, 1, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheQuestWindowCountsTheRaidsWon()
        {
            await new Spec("The quest window counts the wins of a raid to win twice")
                .Given(CharacterHasQuest_For_Times, QuestType.WinRaid, TimeSpaceId, 2)
                .WhenAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .Then(TheQuestWindowShouldRead_Of_, 1, 2)
                .And(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScoreAtTheRequiredOneCompletesAScoreQuest()
        {
            await new Spec("Clearing the named time-space with the required score completes a score quest")
                .Given(CharacterHasQuest_For_Times, QuestType.TsPoint, TimeSpaceId, 800)
                .WhenAsync(Scoring_In_, 800, TimeSpaceId)
                .Then(QuestShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALowerScoreShowsTheBestSoFar()
        {
            await new Spec("A score under the required one leaves the quest open and shows the best score")
                .Given(CharacterHasQuest_For_Times, QuestType.TsPoint, TimeSpaceId, 800)
                .AndAsync(Scoring_In_, 650, TimeSpaceId)
                .WhenAsync(Scoring_In_, 500, TimeSpaceId)
                .Then(QuestShouldBeOpen)
                .And(TheQuestWindowShouldRead_Of_, 650, 800)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScoreInAnotherTimeSpaceIsIgnored()
        {
            await new Spec("A high score in another time-space leaves a score quest open")
                .Given(CharacterHasQuest_For_Times, QuestType.TsPoint, TimeSpaceId, 800)
                .WhenAsync(Scoring_In_, 2000, OtherId)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidDoesNotCountForAScoreQuest()
        {
            await new Spec("A raid sharing the time-space id leaves a score quest open")
                .Given(CharacterHasQuest_For_Times, QuestType.TsPoint, TimeSpaceId, 800)
                .WhenAsync(Winning_, ScriptedInstanceType.Raid, TimeSpaceId)
                .Then(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        private Task Scoring_In_(int points, byte instanceId) =>
            Handler.Handle(new ScriptedInstanceSucceededEvent(Session.Character, ScriptedInstanceType.TimeSpace, instanceId, points));

        private void TheChatShouldSayTheTimeSpaceIsDone_(string count)
        {
            var said = Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Chats.Sayi2Packet>()
                .Single(p => p.Message == Game18NConstString.TimeSpaceStoneCompleted);
            Assert.AreEqual(count, said.Game18NArguments[0]?.ToString());
        }

        private void TheQuestWindowShouldRead_Of_(int current, int required)
        {
            var window = Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Quest.QstiPacket>().Last().QuestSubPacket;
            Assert.AreEqual(((short)current, (short)required), (window.Objective1Current, window.Objective1Required));
        }

        private void TheQuestWindowShouldShowItUnfinished() =>
            Assert.IsFalse(Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Quest.QstiPacket>().Last().QuestSubPacket.ObjectivesCompleted);

        private void CharacterHasARaidQuestFrom_(short npcVNum)
        {
            CharacterHasQuest_For_Times(QuestType.WinRaid, TimeSpaceId, 1);
            TrackedQuest.Quest.QuestObjectives[0].ThirdData = npcVNum;
        }

        private Task TalkingTo_(short npcVNum) =>
            TalkedHandler.Handle(new NpcTalkedEvent(Session.Character,
                Mock.Of<INonPlayableEntity>(n => n.NpcMonster == new NpcMonsterDto { NpcMonsterVNum = npcVNum })));

        private void CharacterHasQuest_For_Times(QuestType type, byte instanceId, int times)
        {
            const short questId = 1500;
            TrackedQuest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                QuestId = questId,
                Quest = new Quest
                {
                    QuestId = questId,
                    QuestType = type,
                    QuestObjectives =
                    [
                        new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = questId, FirstData = instanceId, SecondData = times }
                    ]
                }
            };
            Session.Character.Quests.TryAdd(TrackedQuest.Id, TrackedQuest);
        }

        private Task Winning_(ScriptedInstanceType type, byte instanceId) =>
            Handler.Handle(new ScriptedInstanceSucceededEvent(Session.Character, type, instanceId));

        private void QuestShouldBeComplete() => Assert.IsNotNull(TrackedQuest.ObjectivesCompletedOn);

        private void QuestShouldBeOpen()
        {
            Assert.IsNull(TrackedQuest.ObjectivesCompletedOn);
            Assert.IsNull(TrackedQuest.CompletedOn);
        }
    }
}
