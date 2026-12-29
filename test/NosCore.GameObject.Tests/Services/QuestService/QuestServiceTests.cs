//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class QuestServiceTests
    {
        private TestWorld World;
        private GameObject.Services.QuestService.QuestService Service;
        private StoryScriptService Story;
        private StoryTeleportService Teleports;
        private ClientSession Session;
        private List<ScriptDto> Scripts;
        private List<ScriptOfferDto> ScriptOffers;
        private List<QuestDto> Quests;
        private List<QuestObjectiveDto> QuestObjectives;
        private readonly Mock<IGameEventDispatcher> GameEvents = new();
        private readonly Mock<IMinilandRegistry> Minilands = new();
        private readonly Mock<IMapChangeService> MapChange = new();
        private static readonly Guid MinilandInstanceId = Guid.NewGuid();
        private const short FlowerQuestId = 5981;
        private readonly Mock<IQuestRewardService> RewardService = new();
        private readonly Mock<NosCore.GameObject.Services.BattleService.IRandomProvider> Random = new();
        private readonly Mock<IScriptRunRewardService> RunRewardService = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            ThePrizeHasRoom_(true);
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(0);
            Session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();
            Session.Character.Level = 50;

            Scripts = new List<ScriptDto>();
            ScriptOffers = new List<ScriptOfferDto>();
            Quests = new List<QuestDto>
            {
                new QuestDto
                {
                    QuestId = 1,
                    QuestType = QuestType.GoTo,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsDaily = false,
                    IsSecondary = true,
                    TargetMap = 0,
                    TargetX = 5,
                    TargetY = 5
                },
                new QuestDto
                {
                    QuestId = 2,
                    QuestType = QuestType.Hunt,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsDaily = true,
                    IsSecondary = true
                },
                new QuestDto
                {
                    QuestId = 3,
                    QuestType = QuestType.Hunt,
                    LevelMin = 60,
                    LevelMax = 99,
                    IsDaily = false,
                    IsSecondary = true
                },
                new QuestDto
                {
                    QuestId = 4,
                    QuestType = QuestType.Hunt,
                    LevelMin = 1,
                    LevelMax = 30,
                    IsDaily = false,
                    IsSecondary = true
                },
                new QuestDto
                {
                    QuestId = 5,
                    QuestType = QuestType.Hunt,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsDaily = false,
                    IsSecondary = false
                },
                new QuestDto
                {
                    QuestId = FlowerQuestId,
                    QuestType = QuestType.FlowerQuest,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = true
                },
                new QuestDto
                {
                    QuestId = 10,
                    QuestType = QuestType.Hunt,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = false
                },
                new QuestDto
                {
                    QuestId = 6,
                    QuestType = QuestType.UnKnow,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = true,
                    NextQuestId = 8
                },
                new QuestDto
                {
                    QuestId = 8,
                    QuestType = QuestType.Dialog2,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = true,
                    NextQuestId = 6
                },
                new QuestDto
                {
                    QuestId = 9,
                    QuestType = QuestType.UnKnow,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = true,
                    NextQuestId = 1
                },
                new QuestDto
                {
                    QuestId = 7,
                    QuestType = QuestType.UnKnow,
                    LevelMin = 1,
                    LevelMax = 99,
                    IsSecondary = true
                },
                new QuestDto { QuestId = 703, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99 },
                new QuestDto { QuestId = 704, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99 },
                new QuestDto { QuestId = 1100, QuestType = QuestType.Brings, LevelMin = 1, LevelMax = 99 },
                new QuestDto { QuestId = 5007, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99 }
            };

            QuestObjectives = new List<QuestObjectiveDto>
            {
                new QuestObjectiveDto { QuestId = 1, FirstData = 1 },
                new QuestObjectiveDto { QuestId = 2, FirstData = 1 },
                new QuestObjectiveDto { QuestId = 3, FirstData = 1 },
                new QuestObjectiveDto { QuestId = 4, FirstData = 1 },
                new QuestObjectiveDto { QuestId = 5, FirstData = 1 },
                new QuestObjectiveDto { QuestId = 703, FirstData = 236, SecondData = 32, ThirdData = 42 },
                new QuestObjectiveDto { QuestId = 704, FirstData = 236, SecondData = 30, ThirdData = 30 },
                new QuestObjectiveDto { QuestId = 1100, FirstData = 2000, SecondData = 305, ThirdData = 10, FourthData = 15 },
                new QuestObjectiveDto { QuestId = 5007, FirstData = 1103, ThirdData = 12 }
            };

            var catalog = new GameObject.Services.QuestService.QuestCatalog(Quests, QuestObjectives, new NpcTalkButtonCatalog([]));
            Service = new GameObject.Services.QuestService.QuestService(
                Scripts,
                catalog,
                NullLogger<NosCore.GameObject.Services.QuestService.QuestService>.Instance,
                World.Clock,
                World.LogLanguageLocalizer,
                new IQuestTypeHandler[]
                {
                    World.Create<HuntQuestHandler>(),
                    World.Create<NumberOfKillQuestHandler>(),
                    World.Create<DefeatEnemiesQuestHandler>(),
                    World.Create<GoToQuestHandler>(),
                    World.Create<FlowerQuestHandler>(),
                    new NpcButtonQuestHandler(new NpcTalkButtonCatalog(
                    [
                        new() { NpcTalkButtonId = Guid.NewGuid(), DialogId = 467, Runner = NrunRunnerType.GetXQuestFromDialog2Quest, Argument = 7 },
                    ])),
                },
                GameEvents.Object,
                RewardService.Object,
                Random.Object);
            Teleports = new StoryTeleportService(
                new MapSpotCatalog([new MapSpotDto { MapSpotType = MapSpotType.MinilandArrival, MapId = 20001, MapX = 5, MapY = 8 }]),
                Minilands.Object,
                World.SessionRegistry,
                MapChange.Object);
            Story = new StoryScriptService(
                Scripts,
                ScriptOffers,
                World.WorldConfiguration,
                Service,
                RunRewardService.Object,
                Teleports);
        }

        [TestMethod]
        [DataRow(QuestType.Collect)]
        [DataRow(QuestType.CollectInRaid)]
        public async Task AnItemPickedUpFromTheGroundCountsForACollectQuest(QuestType type)
        {
            const short item = 2643;
            var objective = new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = 7698, FirstData = 3176, SecondData = item, ThirdData = 10, FourthData = 10 };
            var quest = new CharacterQuest
            {
                QuestId = 7698,
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 7698, QuestType = type, QuestObjectives = [objective] }
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), quest);

            Assert.IsTrue(await Service.CountQuestItemAsync(Session.Character, item, 1, QuestItemSource.Pickup));

            Assert.AreEqual(1, quest.ObjectiveProgress[objective.QuestObjectiveId]);
        }

        [TestMethod]
        [DataRow((short)6)]
        [DataRow((short)9)]
        public async Task AQuestWithNothingToDoIsDoneWhenTaken(short questId)
        {
            await new Spec("A quest with no objective that no dialog button names ends when taken")
                .WhenAsync(TakingQuest_, questId)
                .Then(Quest_ShouldBeDone_, questId, true)
                .And(QuestCompletedShouldBeRaisedFor_, questId)
                .And(TheOpeningTalkShouldShowBeforeTheQuestEnds_, questId)
                .ExecuteAsync();
        }

        private void TheOpeningTalkShouldShowBeforeTheQuestEnds_(short questId)
        {
            var sent = Session.LastPackets.Where(p => p is QstlistPacket or QstiPacket).ToList();
            Assert.IsTrue((sent[0] as QstlistPacket)?.QuestSubPackets.Single(q => q?.QuestId == questId)?.QuestToShowInfo);
            Assert.IsInstanceOfType<QstiPacket>(sent[1]);
        }

        [TestMethod]
        public async Task ARewardedQuestWithNothingToDoWaitsForItsRewardToBeCollected()
        {
            await new Spec("A quest with no objective but a reward counts as finished when taken and stays until the reward is collected")
                .Given(QuestHasAReward_, (short)9)
                .WhenAsync(TakingQuest_, (short)9)
                .Then(Quest_ShouldWaitForItsReward_, (short)9)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestNamedByADialogButtonWaitsForIt()
        {
            await new Spec("A quest with no objective that a dialog button names stays open for that button")
                .WhenAsync(TakingQuest_, (short)7)
                .Then(Quest_ShouldBeDone_, (short)7, false)
                .ExecuteAsync();
        }

        private void QuestHasAReward_(short questId) => RewardService.Setup(r => r.HasRewards(questId)).Returns(true);

        private void Quest_ShouldWaitForItsReward_(short questId)
        {
            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == questId);
            Assert.IsNotNull(quest.ObjectivesCompletedOn);
            Assert.IsNull(quest.CompletedOn);
        }

        private async Task TakingQuest_(short questId) =>
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, questId);

        private void Quest_ShouldBeDone_(short questId, bool done) =>
            Assert.AreEqual(done, Session.Character.Quests.Values.Single(q => q.QuestId == questId).CompletedOn is not null);

        private void QuestCompletedShouldBeRaisedFor_(short questId) =>
            Assert.IsTrue(GameEvents.Invocations.Select(i => i.Arguments[0]).OfType<GameObject.Messaging.Events.QuestCompletedEvent>()
                .Any(e => e.Quest.QuestId == questId));

        private void TheYellowLineShouldBe_(Game18NConstString line) =>
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Yellow, line), Session.LastPackets.OfType<SayiPacket>().Single());

        [TestMethod]
        public async Task AQuestThatPaysARewardWaitsForItsClaim()
        {
            await new Spec("A quest with a reward stays in the quest window once its objectives are met")
                .Given(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .WhenAsync(MeetingTheObjectivesOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, false)
                .And(NoRewardShouldBeGiven)
                .And(QuestCompletedShouldBeRaisedTimes_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAQuestPaysItsReward()
        {
            await new Spec("Claiming a quest from its quest window slot pays the reward and ends it")
                .Given(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(TheRewardOf_ShouldBeGivenOnce, (short)2)
                .And(QuestCompletedShouldBeRaisedFor_, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAQuestLeavesTheQuestWindowToItsCompletion()
        {
            await new Spec("Claiming a quest sends no quest window of its own; its completion sends the window and the next quest once")
                .Given(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .And(TheSentPacketsAreForgotten)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(NoQuestWindowShouldBeSentByTheClaim)
                .And(QuestCompletedShouldBeRaisedFor_, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWhosePrizeHasNoRoomStaysToBeClaimed()
        {
            await new Spec("A quest whose prize fits nowhere is not paid and can be claimed again once there is room")
                .Given(Quest_PaysAReward, (short)2)
                .And(ThePrizeHasRoom_, false)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, false)
                .And(QuestCompletedShouldBeRaisedTimes_, 0)
                .ExecuteAsync();
            await new Spec("Once there is room the claim pays")
                .Given(ThePrizeHasRoom_, true)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(QuestCompletedShouldBeRaisedTimes_, 1)
                .ExecuteAsync();
        }

        private void ThePrizeHasRoom_(bool room) =>
            RewardService.Setup(r => r.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()))
                .ReturnsAsync((PlayerComponentBundle _, CharacterQuest quest) =>
                {
                    if (room)
                    {
                        quest.CompletedOn ??= World.Clock.GetCurrentInstant();
                    }
                    return room;
                });

        private void TheSentPacketsAreForgotten() => Session.LastPackets.Clear();

        private void NoQuestWindowShouldBeSentByTheClaim() =>
            Assert.IsFalse(Session.LastPackets.OfType<QstlistPacket>().Any());

        [TestMethod]
        public async Task AQuestWhoseObjectivesAreNotMetCannotBeClaimed()
        {
            await new Spec("Claiming a quest whose objectives are not met pays nothing")
                .Given(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, false)
                .And(NoRewardShouldBeGiven)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWithoutRewardEndsWithItsObjectives()
        {
            await new Spec("A quest with no reward ends as soon as its objectives are met")
                .GivenAsync(TakingQuest_, (short)2)
                .WhenAsync(MeetingTheObjectivesOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(QuestCompletedShouldBeRaisedFor_, (short)2)
                .ExecuteAsync();
        }

        private void Quest_PaysAReward(short questId)
        {
            RewardService.Setup(r => r.HasRewards(questId)).Returns(true);
        }

        private Task MeetingTheObjectivesOf_(short questId) =>
            Service.CompleteQuestAsync(Session.Character, Session.Character.Quests.Values.Single(q => q.QuestId == questId));

        private Task ClaimingTheSlotOf_(short questId) =>
            Story.ClaimAsync(Session.Character, Session.Character.Quests.Values.Single(q => q.QuestId == questId).Slot);

        private void NoRewardShouldBeGiven() =>
            RewardService.Verify(r => r.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<CharacterQuest>()), Times.Never);

        private void TheRewardOf_ShouldBeGivenOnce(short questId) =>
            RewardService.Verify(r => r.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.Is<CharacterQuest>(q => q.QuestId == questId)),
                Times.Once);

        [TestMethod]
        public async Task TwoCompletionsAtOnceRewardAQuestOnce()
        {
            await new Spec("Two events completing the same quest at once complete and reward it once")
                .Given(CharacterHasADefeatQuestNeedingTwoEnemiesInGlacernon)
                .WhenAsync(CompletingTheTrackedQuestTwiceAtOnce)
                .Then(QuestCompletedShouldBeRaisedTimes_, 1)
                .ExecuteAsync();
        }

        private Task CompletingTheTrackedQuestTwiceAtOnce() => Task.WhenAll(
            Task.Run(() => Service.CompleteQuestAsync(Session.Character, _trackedQuest)),
            Task.Run(() => Service.CompleteQuestAsync(Session.Character, _trackedQuest)));

        private void QuestCompletedShouldBeRaisedTimes_(int times) =>
            Assert.AreEqual(times, GameEvents.Invocations.Select(i => i.Arguments[0]).OfType<GameObject.Messaging.Events.QuestCompletedEvent>().Count());

        [TestMethod]
        public async Task AChapterAnNpcOffersDoesNotStartWhenThePreviousOneEnds()
        {
            await new Spec("Finishing a chapter waits for the NPC that offers the next one")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAcknowledgementForAStepTheCharacterIsNotOnIsIgnored()
        {
            CharacterIsOnA_Step("openwin");

            await TheClientAcknowledgesStep_OfScript_((short)610, (byte)3);

            NoScriptPacketShouldBeSent();
            CharacterShouldBeOnStep_OfScript_((short)600, (byte)3);
        }

        [TestMethod]
        [DataRow("openwin")]
        [DataRow("opendual")]
        [DataRow("web")]
        [DataRow("run")]
        [DataRow("time")]
        [DataRow("target")]
        [DataRow("targetoff")]
        public async Task AnAnsweredStepMovesTheStoryOnAtOnce(string stepType)
        {
            CharacterIsOnA_Step(stepType);

            await TheClientAcknowledgesStep_OfScript_((short)600, (byte)3);

            TheNextStepShouldBeSent_OfScript_((short)610, (byte)3);
        }

        [TestMethod]
        public async Task AnUnknownStepTypeHoldsTheStory()
        {
            CharacterIsOnA_Step("unknown");

            await TheClientAcknowledgesStep_OfScript_((short)600, (byte)3);

            NoScriptPacketShouldBeSent();
            CharacterShouldBeOnStep_OfScript_((short)600, (byte)3);
        }

        private void CharacterIsOnA_Step(string stepType)
        {
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 3, ScriptStepId = 600, StepType = stepType, Argument1 = 1 };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 3, ScriptStepId = 610, StepType = "talk", Argument1 = 6844 });
            Session.Character.Script = current;
            Session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task AcknowledgingAStepStartsOnlyTheNextOne()
        {
            await new Spec("Acknowledging a step starts the next one without playing the finished one again")
                .Given(CharacterIsOnTalkStepOneOfScript_, (byte)100)
                .And(NoPacketWasSentYet)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)1, (byte)100)
                .Then(OnlyStep_OfScript_ShouldBeStarted, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcknowledgingTheLastStepBeforeAnOfferedChapterPlaysNoStep()
        {
            await new Spec("Acknowledging the last step of a chapter does not play it again while the next one waits for its NPC")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .And(NoPacketWasSentYet)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(NoStepShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingAnOfferedChapterStartsItsFirstStep()
        {
            await new Spec("Picking a chapter from the NPC's list starts it")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)10, (byte)2)
                .And(TheOfferResultShouldBe_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferedChapterWaitsForItsLevel()
        {
            await new Spec("A chapter is not handed out below its level")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)60)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)1)
                .And(TheOfferResultShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferedChapterWaitsForThePreviousOneToEnd()
        {
            await new Spec("A chapter is not handed out while the one before it is still running")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .And(CharacterIsBackOnStepOneOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)1, (byte)1)
                .And(TheOfferResultShouldBe_, false)
                .And(NoStepShouldBeSent)
                .And(NoQuestNpcShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingAChapterWhileThePreviousOneRunsSaysAMainQuestIsUnderway()
        {
            await new Spec("Taking a chapter before the one before it ends tells the player a main quest is already underway")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .And(CharacterIsBackOnStepOneOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(ThePlayerShouldBeToldAMainQuestIsUnderway)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterBelowItsLevelIsRefusedWithoutAMessage()
        {
            await new Spec("A chapter refused for its level says nothing about a main quest")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)60)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(NoMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterIsOfferedWhileThePreviousOneRuns()
        {
            await new Spec("The NPC asks about its chapter even while the one before it is still running")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .And(CharacterIsBackOnStepOneOfChapterOne)
                .WhenAsync(AskingWhetherNpc_OffersChapter_, (short)331, (byte)2)
                .Then(TheChapterShouldBeOffered_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterIsNotOfferedBelowItsLevel()
        {
            await new Spec("The NPC does not ask about a chapter the character is too low to take")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)60)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(AskingWhetherNpc_OffersChapter_, (short)331, (byte)2)
                .Then(TheChapterShouldBeOffered_, false)
                .And(ThePlayerShouldBeToldTheirLevelIsTooLow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterFurtherOnAsksForTheOneBeforeIt()
        {
            await new Spec("Picking a chapter past the next one says that the chapter before it comes first")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)3, (byte)1)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(AskingWhetherNpc_OffersChapter_, (short)331, (byte)3)
                .Then(TheChapterShouldBeOffered_, false)
                .And(ThePlayerShouldBeToldToCompleteThePreviousQuest)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterAlreadyStartedIsNotOfferedAgain()
        {
            await new Spec("Picking the chapter being played says that a main quest is underway")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)1, (byte)1)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(AskingWhetherNpc_OffersChapter_, (short)331, (byte)1)
                .Then(TheChapterShouldBeOffered_, false)
                .And(ThePlayerShouldBeToldAMainQuestIsUnderway)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterIsOfferedOnlyByItsNpc()
        {
            await new Spec("Another NPC does not ask about the chapter")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(AskingWhetherNpc_OffersChapter_, (short)300, (byte)2)
                .Then(TheChapterShouldBeOffered_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheNpcThatOffersAChapterHandsItOut()
        {
            await new Spec("Another NPC cannot hand out the chapter")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)300)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)1)
                .And(TheOfferResultShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAcknowledgedStepIsNotSentBack()
        {
            await new Spec("Acknowledging a step sends only the next one, so the client does not play the step again")
                .Given(CharacterIsOnTalkStepOneOfScript_, (byte)100)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)1, (byte)100)
                .Then(TheOnlyStepSentShouldBe_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastStepOfAChapterIsNotSentBack()
        {
            await new Spec("Acknowledging a chapter's last step names the next chapter's NPC once and sends no step")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(NoStepShouldBeSent)
                .And(TheQuestNpcShouldBeSentOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClosingAChaptersLastTalkPointsAtTheNextChapterOnce()
        {
            await new Spec("The client closes the last talk and then reports its step: the next chapter is announced once")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(ThePlayerClosesTheTalk)
                .AndAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(TheQuestNpcShouldBeSentOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClosingATalkGoesOnWithTheStory()
        {
            await new Spec("Closing a talk in the middle of a chapter goes on to the next step")
                .Given(CharacterIsOnTalkStepOneOfScript_, (byte)100)
                .WhenAsync(ThePlayerClosesTheTalk)
                .Then(TheOnlyStepSentShouldBe_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingAChapterPointsAtTheNpcThatOffersTheNextOne()
        {
            await new Spec("Finishing a chapter names the NPC, map and level of the next one and says how to find it")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(TheQuestNpcShouldBe_OnMap_AtLevel_, (short)331, (short)1, (short)19)
                .And(ThePlayerShouldBeToldToSearchForNewQuests)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChapterAboveTheCharactersLevelIsStillPointedAt()
        {
            await new Spec("The next chapter is named with the level it opens at even before the character reaches it")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)60)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)2, (byte)1)
                .Then(TheQuestNpcShouldBe_OnMap_AtLevel_, (short)331, (short)1, (short)60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingAnOfferedChapterClearsTheNpcItPointedAt()
        {
            await new Spec("Once the chapter is taken its NPC is no longer named, while its map and level stay")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .WhenAsync(TakingChapter_FromNpc_, (byte)2, (short)331)
                .Then(TheQuestNpcShouldBeCleared_OnMap_AtLevel_, (short)1, (short)19)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStepThatIsNotTheLastPointsAtNoNpc()
        {
            await new Spec("Moving on inside a chapter names no NPC")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterIsOnTheLastStepOfChapterOne)
                .And(CharacterIsBackOnStepOneOfChapterOne)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)1, (byte)1)
                .Then(NoQuestNpcShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWithoutAStoryIsNotPointedAtALaterChapter()
        {
            await new Spec("A chapter that needs another one first is not named to a character that has not played it")
                .Given(Npc_OffersChapter_FromLevel_, (short)331, (byte)2, (byte)19)
                .And(CharacterHasNoScript)
                .WhenAsync(TheScriptRuns)
                .Then(NoQuestNpcShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClassWithItsOwnStartingStorySkipsTheTutorial()
        {
            await new Spec("A new character of a class with a starting story gets that chapter's first step and its side quests")
                .Given(CharacterHasNoScript)
                .And(TheClassStartsAtChapter_WithQuest_, (byte)22, (short)1)
                .WhenAsync(TheScriptRuns)
                .Then(TheStoryShouldBeAtStep_OfChapter_, (short)10, (byte)22)
                .And(Quest_ShouldBeDone_, (short)1, false)
                .ExecuteAsync();
        }

        private void TheClassStartsAtChapter_WithQuest_(byte chapter, short questId)
        {
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = chapter, ScriptStepId = 50, StepType = "quest" });
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = chapter, ScriptStepId = 10, StepType = "talk" });
            World.WorldConfiguration.Value.StartingStories[Session.Character.Class.ToString()] = new()
            {
                [World.WorldConfiguration.Value.CreationOrigin(Session.Character.Class)] = new StartingStory { Chapter = chapter, Quests = [questId] }
            };
        }

        private void TheStoryShouldBeAtStep_OfChapter_(short step, byte chapter) =>
            Assert.AreEqual((chapter, step), (Session.Character.Script?.ScriptId, Session.Character.Script?.ScriptStepId));

        [TestMethod]
        public async Task AddingQuestShouldAddToCharacterQuests()
        {
            await new Spec("Adding quest should add to character quests")
                .WhenAsync(AddingValidQuest)
                .Then(QuestShouldBeAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHuntAsksForACountRolledWithinItsRange()
        {
            Random.Setup(r => r.Next(32, 43)).Returns(39);

            await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, 703);

            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == 703);
            Assert.AreEqual(39, quest.RequiredAmount(quest.Quest.QuestObjectives.Single()));
            Assert.AreEqual(39, quest.GenerateQuestSubPacket(false).Objective1Required);
        }

        [TestMethod]
        public async Task AHuntWithoutARangeAsksForItsCount()
        {

            await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, 704);

            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == 704);
            Assert.AreEqual(30, quest.GenerateQuestSubPacket(false).Objective1Required);
            Random.Verify(r => r.Next(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task AHuntWithoutALowEndAsksForItsHighEnd()
        {
            await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, 5007);

            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == 5007);
            Assert.AreEqual(12, quest.GenerateQuestSubPacket(false).Objective1Required);
            Assert.IsFalse(quest.AreObjectivesComplete());
            Random.Verify(r => r.Next(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task ABringsQuestAsksForACountRolledWithinItsRange()
        {
            Random.Setup(r => r.Next(10, 16)).Returns(13);

            await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, 1100);

            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == 1100);
            Assert.AreEqual(13, quest.RequiredAmount(quest.Quest.QuestObjectives.Single()));
        }

        [TestMethod]
        public async Task AddingQuestWhenLevelTooLowShouldFail()
        {
            await new Spec("Adding quest when level too low should fail")
                .Given(CharacterLevelIsTooLow)
                .WhenAsync(AddingHighLevelQuest)
                .Then(QuestShouldNotBeAdded)
                .And(AddResultShouldBeFalse)
                .And(TheYellowLineShouldBe_, Game18NConstString.LevelTooLowToContinue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingQuestWhenLevelTooHighShouldFail()
        {
            await new Spec("Adding quest when level too high should fail")
                .WhenAsync(AddingLowLevelQuest)
                .Then(QuestShouldNotBeAdded)
                .And(AddResultShouldBeFalse)
                .And(TheYellowLineShouldBe_, Game18NConstString.LevelTooHigh)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AddingAlreadyCompletedQuestShouldFail()
        {
            await new Spec("Adding already completed quest should fail")
                .Given(QuestAlreadyCompleted)
                .WhenAsync(AddingSameQuest)
                .Then(QuestShouldStillBeOne)
                .And(AddResultShouldBeFalse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheStoryCanHandOutACompletedQuestAgain()
        {
            await new Spec("A story step naming a quest the character already completed hands it out again and moves on")
                .Given(QuestAlreadyCompleted)
                .And(CharacterIsOnAStoryStepHandingOutQuest_, (short)1)
                .WhenAsync(TheClientValidatesStep_OfScript_, (short)192, (byte)1)
                .Then(Quest_ShouldBeHeldOpen, (short)1)
                .And(TheNextStepShouldBeSent_OfScript_, (short)194, (byte)1)
                .ExecuteAsync();
        }

        private void CharacterIsOnAStoryStepHandingOutQuest_(short questId)
        {
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 192, StepType = "quest", Argument1 = questId };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 194, StepType = "q_complete", Argument1 = questId });
            Session.Character.Script = current;
            Session.LastPackets.Clear();
        }

        private Task TheClientValidatesStep_OfScript_(short stepId, byte scriptId) =>
            Story.RunScriptAsync(Session.Character, new ScriptClientPacket
            {
                Type = QuestActionType.Validate,
                FirstArgument = 1,
                SecondArgument = scriptId,
                ThirdArgument = stepId,
            });

        private void Quest_ShouldBeHeldOpen(short questId) =>
            Assert.AreEqual(1, Session.Character.Quests.Values.Count(q => q.QuestId == questId && q.CompletedOn == null));

        [TestMethod]
        public async Task AddingDailyQuestAfterCompletionShouldSucceed()
        {
            await new Spec("Adding daily quest after completion should succeed")
                .Given(DailyQuestCompletedYesterday)
                .WhenAsync(AddingSameDailyQuest)
                .Then(DailyQuestShouldBeAddedAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PayingADailyQuestAgainKeepsOnlyItsLastRun()
        {
            await new Spec("Doing a daily quest on another day leaves one finished run, not one for each day")
                .Given(DailyQuestCompletedYesterday)
                .And(TheDailyQuestIsReadyToBePaidAgain)
                .WhenAsync(PayingTheDailyQuest)
                .Then(DailyQuestShouldBeHeldOnce)
                .And(TheDailyQuestIsDoneToday)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyQuestThatEndsByItselfKeepsOnlyItsLastRun()
        {
            await new Spec("A daily quest with nothing to claim leaves one finished run as well")
                .Given(DailyQuestCompletedYesterday)
                .And(TheDailyQuestIsReadyToBePaidAgain)
                .WhenAsync(MeetingTheDailyObjectives)
                .Then(DailyQuestShouldBeHeldOnce)
                .And(TheDailyQuestIsDoneToday)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyQuestDoneEarlierTodayCannotBeTakenAgain()
        {
            await new Spec("A daily quest done in the first minutes of the day waits for the next day")
                .Given(DailyQuestCompletedHoursAgo)
                .WhenAsync(AddingSameDailyQuest)
                .Then(DailyQuestShouldBeHeldOnce)
                .And(AddResultShouldBeFalse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFinishedFlowerQuestCanBeTakenAgain()
        {
            await new Spec("A flower quest finished earlier is handed out again by the next Sound Flower")
                .Given(AFlowerQuestIsFinished)
                .WhenAsync(TakingTheFlowerQuest)
                .Then(TheCharacterHas_FlowerQuests, 2)
                .And(TheCharacterHas_OpenFlowerQuests, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpAFlowerQuestKeepsTheFinishedOne()
        {
            await new Spec("Giving up a flower quest drops the open one and keeps the one finished earlier")
                .Given(AFlowerQuestIsFinished)
                .And(AFlowerQuestIsOpen)
                .WhenAsync(GivingUpTheQuestInSlot_, 5)
                .Then(TheCharacterHas_FlowerQuests, 1)
                .And(TheCharacterHas_OpenFlowerQuests, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOpenFlowerQuestIsNotTakenTwice()
        {
            await new Spec("A flower quest still open is not handed out a second time")
                .Given(AFlowerQuestIsOpen)
                .WhenAsync(TakingTheFlowerQuest)
                .Then(TheCharacterHas_FlowerQuests, 1)
                .And(AddResultShouldBeFalse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestWaitingForItsRewardIsNotTakenTwice()
        {
            await new Spec("A flower quest whose goal is met but whose reward is not claimed yet is not handed out again")
                .Given(AFlowerQuestWaitsForItsReward)
                .WhenAsync(TakingTheFlowerQuest)
                .Then(TheCharacterHas_FlowerQuests, 1)
                .And(AddResultShouldBeFalse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMainQuestCanBeTakenWhileAnotherIsOpen()
        {
            await new Spec("A main quest can be taken while another main quest is open")
                .Given(NonSecondaryQuestAlreadyActive)
                .WhenAsync(AddingAnotherNonSecondaryQuest)
                .Then(TwoMainQuestsShouldBeOpenInTheirOwnSlots)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheQuestJustTakenOpensItsDialog()
        {
            await new Spec("Only the quest just taken opens its dialog")
                .Given(NonSecondaryQuestAlreadyActive)
                .WhenAsync(AddingAnotherNonSecondaryQuest)
                .Then(OnlyTheNewQuestShouldShowItsDialog)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMainQuestIsRefusedWhenTheMainSlotsAreFull()
        {
            await new Spec("A main quest is refused when the five main slots are taken")
                .Given(FiveMainQuestsAreOpen)
                .WhenAsync(AddingAnotherNonSecondaryQuest)
                .Then(AddResultShouldBeFalse)
                .And(TheMainQuestShouldNotBeAdded)
                .And(ThePlayerShouldBeToldTheyCannotAcceptMoreQuests)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ValidateGoToQuestShouldSucceedWhenAtLocation()
        {
            await new Spec("Validate GoTo quest should succeed when at location")
                .Given(CharacterHasGoToQuest)
                .And(CharacterIsAtTargetLocation)
                .WhenAsync(ValidatingQuest)
                .Then(ValidationShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ValidateGoToQuestShouldFailWhenNotAtLocation()
        {
            await new Spec("Validate GoTo quest should fail when not at location")
                .Given(CharacterHasGoToQuest)
                .And(CharacterIsNotAtTargetLocation)
                .WhenAsync(ValidatingQuest)
                .Then(ValidationShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReachingAGoToQuestsPlaceCompletesItAndMovesTheStoryOn()
        {
            await new Spec("Reaching a go-to quest's place completes it and moves to the step after its q_complete")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(CharacterIsAtTargetLocation)
                .WhenAsync(TheClientReachesTheGoToQuestsPlaceThenConfirmsItsStep)
                .Then(Quest_ShouldBeDone_, (short)1, true)
                .And(TheCompletionShouldBeSentInOrder)
                .And(CharacterShouldBeOnStep_OfScript_, (short)900, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReachingAGoToQuestAlreadyDoneOnTheWayLeavesTheStoryStep()
        {
            await new Spec("A qt 1 for a go-to quest the walk already completed does not skip the next story talk")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(CharacterIsAtTargetLocation)
                .AndAsync(MeetingTheObjectivesOf_, (short)1)
                .AndAsync(TheClientAcknowledgesStep_OfScript_, (short)880, (byte)17)
                .And(NoPacketWasSentYet)
                .WhenAsync(TheClientAchievesQuest_, (short)1)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)900, (byte)17)
                .And(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReachingAGoToQuestsPlaceFromAfarDoesNothing()
        {
            await new Spec("A qt 1 sent away from the go-to quest's place neither completes it nor moves the story")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(CharacterIsNotAtTargetLocation)
                .WhenAsync(TheClientAchievesQuest_, (short)1)
                .Then(Quest_ShouldBeDone_, (short)1, false)
                .And(CharacterShouldBeOnStep_OfScript_, (short)880, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AchievingAQuestTheCharacterDoesNotHoldRunsTheCurrentStep()
        {
            await new Spec("A qt 1 naming no held quest runs the current script step")
                .Given(CharacterIsOnTalkStepOneOfScript_, (byte)100)
                .WhenAsync(TheClientAchievesQuest_, (short)999)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheQuestWindowIsUpdatedBeforeTheNextStoryStep()
        {
            await new Spec("A quest ending on its q_complete step closes before the next story step is sent")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(TheCompletionIsWatched)
                .AndAsync(MeetingTheObjectivesOf_, (short)1)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)880, (byte)17)
                .Then(TheQuestShouldHaveClosedBeforeTheNextStep)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CompletingAQuestWaitsForTheClientBeforeTheNextStoryStep()
        {
            await new Spec("A quest ending on its q_complete step leaves the next story step to the client's script 0")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .WhenAsync(MeetingTheObjectivesOf_, (short)1)
                .Then(Quest_ShouldBeDone_, (short)1, true)
                .And(NoScriptPacketShouldBeSent)
                .And(CharacterShouldBeOnStep_OfScript_, (short)880, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientsScriptZeroMovesACompletedQuestsStoryOn()
        {
            await new Spec("The client's script 0 on a completed quest's q_complete step is answered with the next step")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .AndAsync(MeetingTheObjectivesOf_, (short)1)
                .And(NoPacketWasSentYet)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)880, (byte)17)
                .Then(TheNextStepShouldBeSent_OfScript_, (short)900, (byte)17)
                .And(CharacterShouldBeOnStep_OfScript_, (short)900, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientsScriptZeroOnAnUnfinishedQuestLeavesTheStory()
        {
            await new Spec("A script 0 on the q_complete step of a quest still open does not move the story")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(CharacterIsNotAtTargetLocation)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)880, (byte)17)
                .Then(NoScriptPacketShouldBeSent)
                .And(CharacterShouldBeOnStep_OfScript_, (short)880, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingAQPayQuestLeavesTheNextStoryStepToTheClient()
        {
            await new Spec("The Rewards button pays a q_pay quest and leaves the next story step to the client's script 0")
                .GivenAsync(CharacterIsOnTheQPayStepOfQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(TheRewardOf_ShouldBeGivenOnce, (short)2)
                .And(NoScriptPacketShouldBeSent)
                .And(CharacterShouldBeOnStep_OfScript_, (short)545, (byte)3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientsScriptZeroAfterAClaimMovesTheStoryOn()
        {
            await new Spec("The client's script 0 on the q_pay step of a claimed quest is answered with the next step")
                .GivenAsync(CharacterIsOnTheQPayStepOfQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .AndAsync(ClaimingTheSlotOf_, (short)2)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)545, (byte)3)
                .Then(TheNextStepShouldBeSent_OfScript_, (short)550, (byte)3)
                .And(TheRewardOf_ShouldBeGivenOnce, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextStoryQuestPaysTheFinishedOneAndTakesItsSlot()
        {
            await new Spec("A finished story quest nobody claimed is paid when the story hands out the next one, which stands alone in the story slot")
                .Given(TheStoryHandsOut_, (short)1)
                .And(TheStoryHandsOut_, (short)2)
                .And(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(TakingQuest_, (short)1)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(TheRewardOf_ShouldBeGivenOnce, (short)2)
                .And(OnlyQuest_ShouldBeInTheStorySlot, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoryQuestWhosePrizeHasNoRoomLeavesTheStorySlotToTheNextOne()
        {
            await new Spec("A finished story quest whose prize has no room stays open outside the story slot, and can be claimed there")
                .Given(TheStoryHandsOut_, (short)1)
                .And(TheStoryHandsOut_, (short)2)
                .And(Quest_PaysAReward, (short)2)
                .And(ThePrizeHasRoom_, false)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(TakingQuest_, (short)1)
                .Then(Quest_ShouldBeDone_, (short)2, false)
                .And(OnlyQuest_ShouldBeInTheStorySlot, (short)1)
                .ExecuteAsync();
            await new Spec("Once there is room the claim pays")
                .Given(ThePrizeHasRoom_, true)
                .WhenAsync(ClaimingTheSlotOf_, (short)2)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASideQuestLeavesTheFinishedStoryQuestToBeClaimed()
        {
            await new Spec("Taking a quest outside the story leaves a finished story quest waiting for its claim")
                .Given(TheStoryHandsOut_, (short)2)
                .And(Quest_PaysAReward, (short)2)
                .AndAsync(TakingQuest_, (short)2)
                .AndAsync(MeetingTheObjectivesOf_, (short)2)
                .WhenAsync(TakingQuest_, (short)1)
                .Then(Quest_ShouldBeDone_, (short)2, false)
                .And(OnlyQuest_ShouldBeInTheStorySlot, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComingBackAfterTheAwaitedQuestIsDoneMovesTheStoryOn()
        {
            await new Spec("Entering the world on the q_complete step of a quest already done sends the next step")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(Quest_IsDone, (short)1)
                .WhenAsync(ResumingTheStory)
                .Then(TheNextStepShouldBeSent_OfScript_, (short)900, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComingBackWithTheAwaitedQuestDoneButItsRewardUnclaimedMovesTheStoryOn()
        {
            await new Spec("Entering the world on the q_complete step of a quest whose reward still waits sends the next step")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .And(Quest_WaitsForItsClaim, (short)1)
                .WhenAsync(ResumingTheStory)
                .Then(TheNextStepShouldBeSent_OfScript_, (short)900, (byte)17)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ComingBackBeforeTheAwaitedQuestIsDoneRepeatsTheStep()
        {
            await new Spec("Entering the world on the q_complete step of an open quest sends that step again")
                .Given(CharacterIsOnTheQCompleteStepOfAGoToQuest)
                .WhenAsync(ResumingTheStory)
                .Then(TheNextStepShouldBeSent_OfScript_, (short)880, (byte)17)
                .ExecuteAsync();
        }

        private void Quest_IsDone(short questId)
        {
            var quest = Session.Character.Quests.Values.Single(q => q.QuestId == questId);
            quest.ObjectivesCompletedOn = quest.CompletedOn = World.Clock.GetCurrentInstant();
        }

        private void Quest_WaitsForItsClaim(short questId) =>
            Session.Character.Quests.Values.Single(q => q.QuestId == questId).ObjectivesCompletedOn = World.Clock.GetCurrentInstant();

        private Task ResumingTheStory() => Story.ResumeAsync(Session.Character);

        [TestMethod]
        public async Task ComingBackPaysOnlyTheStoryQuestsTheStoryMovedOnFrom()
        {
            await new Spec("Entering the world pays the finished story quest of an earlier step and leaves the one of the current step to be claimed")
                .Given(TheStoryHandsOut_, (short)2)
                .And(TheStoryHandsOut_, (short)5)
                .And(CharacterHoldsFinishedQuest_, (short)2)
                .And(CharacterHoldsFinishedQuest_, (short)5)
                .And(CharacterIsPastTheStepOfQuest_, (short)5)
                .WhenAsync(PayingThePassedStoryQuests)
                .Then(Quest_ShouldBeDone_, (short)2, true)
                .And(Quest_ShouldBeDone_, (short)5, false)
                .ExecuteAsync();
        }

        private Task PayingThePassedStoryQuests() => Service.PayPassedStoryQuestsAsync(Session.Character);

        private void CharacterHoldsFinishedQuest_(short questId)
        {
            var quest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                CharacterId = Session.Character.VisualId,
                QuestId = questId,
                Quest = new Quest { QuestId = questId, QuestType = QuestType.Hunt, QuestObjectives = [] },
                ObjectivesCompletedOn = World.Clock.GetCurrentInstant(),
            };
            Session.Character.Quests.TryAdd(quest.Id, quest);
        }

        private void CharacterIsPastTheStepOfQuest_(short questId) =>
            Session.Character.Script = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = (short)(1001 + questId), StepType = "q_complete", Argument1 = questId };

        private void TheStoryHandsOut_(short questId) =>
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = (short)(1000 + questId), StepType = "quest", Argument1 = questId });

        private void OnlyQuest_ShouldBeInTheStorySlot(short questId) =>
            Assert.AreEqual(questId, Session.LastPackets.OfType<QstlistPacket>().Last().QuestSubPackets?.OfType<QuestSubPacket>()
                .Single(q => q.QuestSlot == CharacterQuest.StorySlot).QuestId);

        private async Task CharacterIsOnTheQPayStepOfQuest_(short questId)
        {
            Quest_PaysAReward(questId);
            await TakingQuest_(questId);
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 3, ScriptStepId = 545, StepType = "q_pay", Argument1 = questId };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 3, ScriptStepId = 550, StepType = "talk", Argument1 = 6844 });
            Session.Character.Script = current;
            Session.LastPackets.Clear();
        }

        private async Task TheClientReachesTheGoToQuestsPlaceThenConfirmsItsStep()
        {
            await Story.AchieveAsync(Session.Character, 1);
            await TheClientAcknowledgesStep_OfScript_(880, 17);
        }

        private void NoScriptPacketShouldBeSent() => Assert.IsFalse(Session.LastPackets.OfType<ScriptPacket>().Any());

        private void TheNextStepShouldBeSent_OfScript_(short stepId, byte scriptId) =>
            PacketAssert.AreEqual(new ScriptPacket { ScriptId = scriptId, ScriptStepId = stepId },
                Session.LastPackets.OfType<ScriptPacket>().Single());

        private bool _stepSentBeforeTheQuestClosed = true;

        private void CharacterIsOnTheQCompleteStepOfAGoToQuest()
        {
            CharacterHasGoToQuest();
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 17, ScriptStepId = 880, StepType = "q_complete", Argument1 = 1 };
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 17, ScriptStepId = 870, StepType = "quest", Argument1 = 1 });
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 17, ScriptStepId = 900, StepType = "talk", Argument1 = 6844 });
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 17, ScriptStepId = 910, StepType = "talk", Argument1 = 6845 });
            Session.Character.Script = current;
            Session.LastPackets.Clear();
        }

        private void TheCompletionIsWatched() =>
            GameEvents.Setup(g => g.RaiseAsync(It.IsAny<GameObject.Messaging.Events.QuestCompletedEvent>()))
                .Callback(() => _stepSentBeforeTheQuestClosed = Session.LastPackets.OfType<ScriptPacket>().Any())
                .Returns(Task.CompletedTask);

        private void TheQuestShouldHaveClosedBeforeTheNextStep()
        {
            Assert.IsFalse(_stepSentBeforeTheQuestClosed);
            Assert.AreEqual(1, Session.LastPackets.OfType<ScriptPacket>().Count());
        }

        private Task TheClientAchievesQuest_(short questId) => Story.AchieveAsync(Session.Character, questId);

        private void TheCompletionShouldBeSentInOrder()
        {
            var sent = Session.LastPackets.Where(p => p is MsgiPacket or TargetOffPacket or QstiPacket or ScriptPacket).ToList();
            Assert.AreEqual(4, sent.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.QuestComplete }, sent[0]);
            PacketAssert.AreEqual(new TargetOffPacket { QuestId = 1, TargetMap = 0, TargetX = 5, TargetY = 5 }, sent[1]);
            Assert.IsInstanceOfType<QstiPacket>(sent[2]);
            PacketAssert.AreEqual(new ScriptPacket { ScriptId = 17, ScriptStepId = 900 }, sent[3]);
        }

        [TestMethod]
        public async Task ValidateNonExistentQuestShouldFail()
        {
            await new Spec("Validate non-existent quest should fail")
                .WhenAsync(ValidatingNonExistentQuest)
                .Then(ValidationShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingRequiredMobsShouldCompleteHuntObjectives()
        {
            await new Spec("Killing the last required mob should complete hunt objectives")
                .Given(CharacterHasHuntQuestWithOneKillRemaining)
                .WhenAsync(KillingTheRequiredMob)
                .Then(ObjectivesShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastKillLeavesTheWindowToTheCompletion()
        {
            await new Spec("The kill that completes a hunt says the count, then the quest is complete, then its done window, once")
                .Given(CharacterHasHuntQuestWithOneKillRemaining)
                .WhenAsync(KillingTheRequiredMob)
                .Then(TheHuntShouldBeAnnouncedThenCompletedWithOneWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingEarlyMobsShouldNotCompleteHuntObjectives()
        {
            await new Spec("Killing a mob before target count should not complete hunt objectives")
                .Given(CharacterHasHuntQuestNeedingFiveKills)
                .WhenAsync(KillingOneMob)
                .Then(ObjectivesShouldBeIncomplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingMoreThanRequiredClampsObjectiveProgress()
        {
            await new Spec("Progress clamps at required count, never exceeds it on extra kills")
                .Given(CharacterHasHuntQuestNeedingTwoKills)
                .WhenAsync(KillingTheRequiredMobThreeTimes)
                .Then(ObjectiveProgressShouldBe_, 2)
                .And(ObjectivesShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingUnrelatedMobDoesNotAdvanceObjective()
        {
            await new Spec("Killing a mob that does not match any objective FirstData leaves progress at zero")
                .Given(CharacterHasHuntQuestNeedingFiveKills)
                .WhenAsync(KillingADifferentMob)
                .Then(ObjectiveProgressShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnyMonsterKilledInATimeSpaceCountsTowardsADefeatQuest()
        {
            await new Spec("Any monster killed inside a time-space counts towards a quest to defeat enemies in a time-space")
                .Given(CharacterHasADefeatQuestNeedingTwoKillsInATimeSpace)
                .And(TheCharacterIsInATimeSpace)
                .WhenAsync(KillingADifferentMob)
                .Then(ObjectiveProgressShouldBe_, 1)
                .And(ObjectivesShouldBeIncomplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastTimeSpaceKillCompletesADefeatQuest()
        {
            await new Spec("The second kill inside a time-space completes a quest to defeat two enemies there")
                .Given(CharacterHasADefeatQuestNeedingTwoKillsInATimeSpace)
                .And(TheCharacterIsInATimeSpace)
                .WhenAsync(KillingADifferentMob)
                .AndAsync(KillingTheRequiredMob)
                .Then(ObjectivesShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillsOutsideATimeSpaceDoNotCountTowardsADefeatQuest()
        {
            await new Spec("A monster killed on an ordinary map does not count towards a quest to defeat enemies in a time-space")
                .Given(CharacterHasADefeatQuestNeedingTwoKillsInATimeSpace)
                .WhenAsync(KillingADifferentMob)
                .Then(ObjectiveProgressShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DefeatingAnEnemyPlayerCountsTowardsAnAct4DefeatQuest()
        {
            await new Spec("Defeating a player of the other faction counts towards a quest to defeat enemies in Glacernon")
                .Given(CharacterHasADefeatQuestNeedingTwoEnemiesInGlacernon)
                .WhenAsync(DefeatingAnEnemyPlayer)
                .Then(ObjectiveProgressShouldBe_, 1)
                .And(ObjectivesShouldBeIncomplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastEnemyPlayerCompletesAnAct4DefeatQuest()
        {
            await new Spec("The second enemy player defeated completes a quest to defeat two enemies in Glacernon")
                .Given(CharacterHasADefeatQuestNeedingTwoEnemiesInGlacernon)
                .WhenAsync(DefeatingAnEnemyPlayer)
                .AndAsync(DefeatingAnEnemyPlayer)
                .Then(ObjectivesShouldBeComplete)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEnemyPlayerDoesNotCountTowardsATimeSpaceDefeatQuest()
        {
            await new Spec("Defeating an enemy player does not count towards a quest to defeat enemies in a time-space")
                .Given(CharacterHasADefeatQuestNeedingTwoKillsInATimeSpace)
                .WhenAsync(DefeatingAnEnemyPlayer)
                .Then(ObjectiveProgressShouldBe_, 0)
                .ExecuteAsync();
        }

        private void CharacterHasADefeatQuestNeedingTwoEnemiesInGlacernon()
        {
            var objective = new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), FirstData = 9998, SecondData = 2 };
            _trackedQuest = new CharacterQuest
            {
                QuestId = 7525,
                Quest = new Quest { QuestId = 7525, QuestType = QuestType.DefeatEnemies, QuestObjectives = [objective] },
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private Task DefeatingAnEnemyPlayer() => Service.OnEnemyPlayerDefeatedAsync(Session.Character);

        private void CharacterHasADefeatQuestNeedingTwoKillsInATimeSpace()
        {
            var objective = new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), FirstData = 9999, SecondData = 2 };
            _trackedQuest = new CharacterQuest
            {
                QuestId = 7500,
                Quest = new Quest { QuestId = 7500, QuestType = QuestType.DefeatEnemies, QuestObjectives = [objective] },
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private void TheCharacterIsInATimeSpace() =>
            Session.Character.MapInstance.MapInstanceType = NosCore.Data.Enumerations.Map.MapInstanceType.TimeSpaceInstance;

        private void CharacterHasHuntQuestNeedingTwoKills()
        {
            var objective = new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(),
                FirstData = TargetMobVNum,
                SecondData = 2,
            };
            var quest = new Quest
            {
                QuestId = 12,
                QuestType = QuestType.Hunt,
                QuestObjectives = new List<QuestObjectiveDto> { objective },
            };
            _trackedQuest = new CharacterQuest
            {
                QuestId = 12,
                Quest = quest,
                CompletedOn = null,
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private async Task KillingTheRequiredMobThreeTimes()
        {
            for (var i = 0; i < 3; i++)
            {
                await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = TargetMobVNum });
            }
        }

        private async Task KillingADifferentMob()
        {
            await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = 999 });
        }

        private void ObjectiveProgressShouldBe_(int expected)
        {
            var objectiveId = _trackedQuest.Quest.QuestObjectives.First().QuestObjectiveId;
            _trackedQuest.ObjectiveProgress.TryGetValue(objectiveId, out var progress);
            Assert.AreEqual(expected, progress);
        }

        private bool AddQuestResult;
        private bool ValidateResult;

        private async Task AddingValidQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 1);
        }

        private void CharacterLevelIsTooLow()
        {
            Session.Character.Level = 10;
        }

        private async Task AddingHighLevelQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 3);
        }

        private async Task AddingLowLevelQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 4);
        }

        private void QuestAlreadyCompleted()
        {
            var quest = new Quest
            {
                QuestId = 1,
                QuestType = QuestType.Hunt,
                IsDaily = false,
                QuestObjectives = new List<QuestObjectiveDto>()
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1,
                Quest = quest,
                CompletedOn = World.Clock.GetCurrentInstant()
            });
        }

        private async Task AddingSameQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 1);
        }

        private void DailyQuestCompletedYesterday()
        {
            World.Clock.Reset(ServerTime.At(2026, 12, 2, 0, 5));
            var quest = new Quest
            {
                QuestId = 2,
                QuestType = QuestType.Hunt,
                IsDaily = true,
                QuestObjectives = new List<QuestObjectiveDto>()
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 2,
                Quest = quest,
                CompletedOn = ServerTime.At(2026, 12, 1, 23, 50)
            });
        }

        private void DailyQuestCompletedHoursAgo()
        {
            DailyQuestCompletedYesterday();
            World.Clock.Reset(ServerTime.At(2026, 12, 2, 23, 50));
            Session.Character.Quests.Values.Single(q => q.QuestId == 2).CompletedOn = ServerTime.At(2026, 12, 2, 0, 5);
        }

        private void TheDailyQuestIsReadyToBePaidAgain()
        {
            var run = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                QuestId = 2,
                Quest = Session.Character.Quests.Values.Single(q => q.QuestId == 2).Quest,
                ObjectivesCompletedOn = World.Clock.GetCurrentInstant()
            };
            Session.Character.Quests.TryAdd(run.Id, run);
        }

        private Task PayingTheDailyQuest() => Service.PayQuestAsync(Session.Character, 2);

        private Task MeetingTheDailyObjectives() =>
            Service.CompleteQuestAsync(Session.Character, Session.Character.Quests.Values.Single(q => q.QuestId == 2 && q.CompletedOn == null));

        private void TheDailyQuestIsDoneToday() =>
            Assert.IsTrue(Session.Character.Quests.Values.Single(q => q.QuestId == 2).IsDoneAt(World.Clock.GetCurrentInstant()));

        private void DailyQuestShouldBeHeldOnce()
        {
            Assert.AreEqual(1, Session.Character.Quests.Values.Count(q => q.QuestId == 2));
        }

        private async Task AddingSameDailyQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 2);
        }

        private void NonSecondaryQuestAlreadyActive()
        {
            var quest = new Quest
            {
                QuestId = 5,
                QuestType = QuestType.Hunt,
                IsSecondary = false,
                QuestObjectives = new List<QuestObjectiveDto>()
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 5,
                Quest = quest,
                CompletedOn = null
            });
        }

        private void QuestFiveIsOpenInSlotTwo()
        {
            NonSecondaryQuestAlreadyActive();
            Session.Character.Quests.Values.Single().Slot = 2;
        }

        private async Task AddingAnotherNonSecondaryQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Validate, 10);
        }

        private void FiveMainQuestsAreOpen()
        {
            for (byte slot = 0; slot < 5; slot++)
            {
                Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
                {
                    QuestId = (short)(100 + slot),
                    Slot = slot,
                    Quest = new Quest { QuestId = (short)(100 + slot), QuestType = QuestType.Hunt, QuestObjectives = new List<QuestObjectiveDto>() },
                });
            }
        }

        private void TwoMainQuestsShouldBeOpenInTheirOwnSlots()
        {
            Assert.IsTrue(AddQuestResult);
            CollectionAssert.AreEquivalent(new byte[] { 0, 1 }, Session.Character.Quests.Values.Select(q => q.Slot).ToArray());
        }

        private void OnlyTheNewQuestShouldShowItsDialog()
        {
            var list = Session.LastPackets.OfType<QstlistPacket>().Last().QuestSubPackets;
            Assert.IsTrue(list.Single(q => q?.QuestId == 10)?.QuestToShowInfo);
            Assert.IsFalse(list.Single(q => q?.QuestId == 5)?.QuestToShowInfo);
        }

        private void TheMainQuestShouldNotBeAdded()
        {
            Assert.IsFalse(Session.Character.Quests.Values.Any(q => q.QuestId == 10));
        }

        private void CharacterHasGoToQuest()
        {
            var quest = new Quest
            {
                QuestId = 1,
                QuestType = QuestType.GoTo,
                TargetMap = 0,
                TargetX = 5,
                TargetY = 5,
                QuestObjectives = new List<QuestObjectiveDto>()
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1,
                Quest = quest,
                CompletedOn = null
            });
        }

        private void CharacterIsAtTargetLocation()
        {
            Session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            Session.Character.PositionX = 5;
            Session.Character.PositionY = 5;
        }

        private void CharacterIsNotAtTargetLocation()
        {
            Session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            Session.Character.PositionX = 50;
            Session.Character.PositionY = 50;
        }

        private async Task ValidatingQuest()
        {
            ValidateResult = await Service.ValidateQuestAsync(Session.Character, 1);
        }

        private async Task ValidatingNonExistentQuest()
        {
            ValidateResult = await Service.ValidateQuestAsync(Session.Character, 999);
        }

        private void QuestShouldBeAdded()
        {
            Assert.IsTrue(Session.Character.Quests.Values.Any(q => q.QuestId == 1));
            Assert.IsTrue(AddQuestResult);
        }

        private void QuestShouldNotBeAdded()
        {
            Assert.IsFalse(Session.Character.Quests.Values.Any(q => q.QuestId == 3 || q.QuestId == 4));
        }

        private void QuestShouldStillBeOne()
        {
            Assert.AreEqual(1, Session.Character.Quests.Count);
        }

        [TestMethod]
        public async Task AnyKillCountsTowardsTheFlowerQuest()
        {
            await new Spec("Every monster killed counts one step of a Sound Flower quest")
                .Given(AFlowerQuestNeedingFiveKills)
                .WhenAsync(Killing_DifferentMonsters, 4)
                .Then(TheFlowerQuestShows_Kills, 4)
                .And(TheFlowerQuestIsDone_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFifthKillCompletesTheFlowerQuest()
        {
            await new Spec("The fifth kill completes a Sound Flower quest")
                .Given(AFlowerQuestNeedingFiveKills)
                .WhenAsync(Killing_DifferentMonsters, 5)
                .Then(TheFlowerQuestIsDone_, true)
                .And(QuestCompletedShouldBeRaisedFor_, FlowerQuestId)
                .ExecuteAsync();
        }

        private void AFlowerQuestNeedingFiveKills()
        {
            var objective = new QuestObjectiveDto { QuestObjectiveId = Guid.NewGuid(), QuestId = FlowerQuestId, FirstData = 5 };
            _trackedQuest = new CharacterQuest
            {
                QuestId = FlowerQuestId,
                Quest = new Quest
                {
                    QuestId = FlowerQuestId,
                    QuestType = QuestType.FlowerQuest,
                    IsSecondary = true,
                    QuestObjectives = new List<QuestObjectiveDto> { objective }
                },
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private async Task Killing_DifferentMonsters(int kills)
        {
            for (short i = 0; i < kills; i++)
            {
                await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = (short)(100 + i) });
            }
        }

        private void TheFlowerQuestShows_Kills(int kills) =>
            Assert.AreEqual(kills, _trackedQuest.ObjectiveProgress.Values.Single());

        private void TheFlowerQuestIsDone_(bool done) => Assert.AreEqual(done, _trackedQuest.CompletedOn is not null);

        private void AFlowerQuestIsFinished() => AFlowerQuestWith(World.Clock.GetCurrentInstant());

        private void AFlowerQuestIsOpen() => AFlowerQuestWith(null);

        private void AFlowerQuestWith(NodaTime.Instant? completedOn)
        {
            var quest = new Quest
            {
                QuestId = FlowerQuestId,
                QuestType = QuestType.FlowerQuest,
                IsSecondary = true,
                QuestObjectives = new List<QuestObjectiveDto>()
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = FlowerQuestId,
                Quest = quest,
                Slot = 5,
                CompletedOn = completedOn
            });
        }

        private void AFlowerQuestWaitsForItsReward()
        {
            AFlowerQuestIsOpen();
            Session.Character.Quests.Values.Single(q => q.QuestId == FlowerQuestId).ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
        }

        private async Task TakingTheFlowerQuest()
        {
            AddQuestResult = await Service.AddQuestAsync(Session.Character, QuestActionType.Achieve, FlowerQuestId);
        }

        private void TheCharacterHas_FlowerQuests(int count)
        {
            Assert.AreEqual(count, Session.Character.Quests.Values.Count(q => q.QuestId == FlowerQuestId));
        }

        private void TheCharacterHas_OpenFlowerQuests(int count)
        {
            Assert.AreEqual(count, Session.Character.Quests.Values.Count(q => q.QuestId == FlowerQuestId && q.CompletedOn == null));
        }

        private void DailyQuestShouldBeAddedAgain()
        {
            Assert.AreEqual(2, Session.Character.Quests.Values.Count(q => q.QuestId == 2));
        }

        private void AddResultShouldBeFalse()
        {
            Assert.IsFalse(AddQuestResult);
        }

        private void ValidationShouldSucceed()
        {
            Assert.IsTrue(ValidateResult);
        }

        private void ValidationShouldFail()
        {
            Assert.IsFalse(ValidateResult);
        }

        private CharacterQuest _trackedQuest;
        private const short TargetMobVNum = 42;

        private void CharacterHasHuntQuestWithOneKillRemaining()
        {
            var objective = new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(),
                FirstData = TargetMobVNum,
                SecondData = 5
            };
            var quest = new Quest
            {
                QuestId = 10,
                QuestType = QuestType.Hunt,
                QuestObjectives = new List<QuestObjectiveDto> { objective }
            };
            _trackedQuest = new CharacterQuest
            {
                QuestId = 10,
                Quest = quest,
                CompletedOn = null
            };
            _trackedQuest.ObjectiveProgress[objective.QuestObjectiveId] = 4;
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private void CharacterHasHuntQuestNeedingFiveKills()
        {
            var objective = new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(),
                FirstData = TargetMobVNum,
                SecondData = 5
            };
            var quest = new Quest
            {
                QuestId = 11,
                QuestType = QuestType.Hunt,
                QuestObjectives = new List<QuestObjectiveDto> { objective }
            };
            _trackedQuest = new CharacterQuest
            {
                QuestId = 11,
                Quest = quest,
                CompletedOn = null
            };
            Session.Character.Quests.TryAdd(Guid.NewGuid(), _trackedQuest);
        }

        private async Task KillingTheRequiredMob()
        {
            await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = TargetMobVNum });
        }

        private async Task KillingOneMob()
        {
            await Service.OnMonsterKilledAsync(Session.Character, new NpcMonsterDto { NpcMonsterVNum = TargetMobVNum });
        }

        private void TheHuntShouldBeAnnouncedThenCompletedWithOneWindow()
        {
            var order = Session.LastPackets
                .Where(p => p is Sayi2Packet { Message: Game18NConstString.Hunting } or MsgiPacket { Message: Game18NConstString.QuestComplete } or QstiPacket)
                .Select(p => p?.GetType().Name).ToList();
            CollectionAssert.AreEqual(new[] { nameof(Sayi2Packet), nameof(MsgiPacket), nameof(QstiPacket) }, order);
        }

        private void ObjectivesShouldBeComplete()
        {
            Assert.IsTrue(_trackedQuest.AreObjectivesComplete());
        }

        private void ObjectivesShouldBeIncomplete()
        {
            Assert.IsFalse(_trackedQuest.AreObjectivesComplete());
            Assert.IsNull(_trackedQuest.CompletedOn);
        }

        [TestMethod]
        public async Task GivingUpAQuestRemovesItAndClosesItsWindow()
        {
            await new Spec("Giving up a quest removes it, says so and sends the quest list without it")
                .Given(QuestFiveIsOpenInSlotTwo)
                .WhenAsync(GivingUpTheQuestInSlot_, 2)
                .Then(CharacterShouldHaveNoQuest)
                .And(TheQuestShouldBeCancelledAndTheListSentWithoutIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpAQuestTheCharacterDoesNotHaveDoesNothing()
        {
            await new Spec("Giving up a quest the character does not have changes nothing")
                .Given(QuestFiveIsOpenInSlotTwo)
                .WhenAsync(GivingUpTheQuestInSlot_, 9)
                .Then(QuestShouldStillBeOne)
                .And(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GivingUpGoesByTheQuestWindowSlotNotTheQuestId()
        {
            await new Spec("Giving up names the quest window slot, so the quest's own id gives up nothing")
                .Given(QuestFiveIsOpenInSlotTwo)
                .WhenAsync(GivingUpTheQuestInSlot_, 5)
                .Then(QuestShouldStillBeOne)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ValidatingTheCurrentStepMovesToTheNextOne()
        {
            await new Spec("Validating the current script step moves the character to the next step")
                .Given(CharacterIsOnTalkStepOneOfScript_, (byte)100)
                .WhenAsync(RunningTheCurrentStepAs_, QuestActionType.Validate)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientAcknowledgingATargetStepMovesToTheNextOne()
        {
            await new Spec("The client acknowledging a target step moves the character to the next step")
                .Given(CharacterIsOn_StepOneOfScript_, "target", (byte)100)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)1, (byte)100)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientAcknowledgingAMoveStepMovesToTheNextOne()
        {
            await new Spec("The client acknowledging a move step moves the character to the next step")
                .Given(CharacterIsOn_StepOneOfScript_, "move", (byte)100)
                .WhenAsync(TheClientAcknowledgesStep_OfScript_, (short)1, (byte)100)
                .Then(CharacterShouldBeOnStep_OfScript_, (short)2, (byte)100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunStepWithADestinationAsksToTeleport()
        {
            await new Spec("The client playing a run step that has a destination is asked whether to teleport there")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .WhenAsync(TheClientReportsRun_, (short)200)
                .Then(TheTeleportQuestionTo___ShouldBeSent, 1, 81L, 33L)
                .And(TheRunStepShouldBeTheOfferedTeleport)
                .And(NoStepShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunStepLeadingToTheMinilandTakesThePlayerToTheirOwnWithoutAsking()
        {
            await new Spec("The run that shows the Miniland takes the player straight to their own")
                .Given(ThePlayerHasAMiniland)
                .And(CharacterIsOnRun_LeadingTo___, (short)12, (short)20001, (short)5, (short)8)
                .WhenAsync(TheClientReportsRun_, (short)12)
                .Then(ThePlayerShouldBeTakenToTheirMinilandAt__, 5, 8)
                .And(NoTeleportShouldBeOffered)
                .And(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadPlayerIsNotTakenToTheirMiniland()
        {
            await new Spec("Reporting the Miniland run while dead moves nobody")
                .Given(ThePlayerHasAMiniland)
                .And(CharacterIsOnRun_LeadingTo___, (short)12, (short)20001, (short)5, (short)8)
                .And(ThePlayerIsDead)
                .WhenAsync(TheClientReportsRun_, (short)12)
                .Then(ThePlayerShouldNotBeTakenAnywhere)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(MapInstanceType.RaidInstance)]
        [DataRow(MapInstanceType.TimeSpaceInstance)]
        public async Task ARunStepDoesNotLeadOutOfAnInstance(MapInstanceType instance)
        {
            await new Spec("Reporting the Miniland run inside an instance moves nobody")
                .Given(ThePlayerHasAMiniland)
                .And(CharacterIsOnRun_LeadingTo___, (short)12, (short)20001, (short)5, (short)8)
                .And(ThePlayerIsInA_, instance)
                .WhenAsync(TheClientReportsRun_, (short)12)
                .Then(ThePlayerShouldNotBeTakenAnywhere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunStepAsksNothingInsideAnInstance()
        {
            await new Spec("Reporting a run that asks to teleport opens no question inside an instance")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .And(ThePlayerIsInA_, MapInstanceType.RaidInstance)
                .WhenAsync(TheClientReportsRun_, (short)200)
                .Then(NoPacketShouldBeSent)
                .And(NoTeleportShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportRefusedToADeadPlayerIsOfferedOnceTheyStandUp()
        {
            await new Spec("A player who was dead when the run played is asked once alive, and goes")
                .Given(ThePlayerHasAMiniland)
                .And(CharacterIsOnRun_LeadingTo___, (short)12, (short)20001, (short)5, (short)8)
                .And(ThePlayerIsDead)
                .WhenAsync(TheClientReportsRun_, (short)12)
                .AndAsync(TheMapTicks)
                .Then(NoPacketShouldBeSent)
                .When(ThePlayerStandsUp)
                .AndAsync(TheMapTicks)
                .Then(TheTeleportQuestionTo___ShouldBeSent, 20001, 5L, 8L)
                .WhenAsync(ThePlayerAcceptsTheTeleportTo___, 20001, 5L, 8L)
                .Then(ThePlayerShouldBeTakenToTheirMinilandAt__, 5, 8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportRefusedInAnInstanceIsOfferedOnceOutside()
        {
            await new Spec("A player who was in a time-space when the run played is asked once outside, and only once")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .And(ThePlayerIsInA_, MapInstanceType.TimeSpaceInstance)
                .WhenAsync(TheClientReportsRun_, (short)200)
                .AndAsync(TheMapTicks)
                .Then(NoPacketShouldBeSent)
                .When(ThePlayerIsInA_, MapInstanceType.BaseMapInstance)
                .AndAsync(TheMapTicks)
                .AndAsync(TheMapTicks)
                .Then(TheTeleportQuestionTo___ShouldBeSent, 1, 81L, 33L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAnswerRefusedInAnInstanceIsAskedAgainOutside()
        {
            await new Spec("Accepting inside a raid moves nobody and uses nothing up")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .WhenAsync(TheClientReportsRun_, (short)200)
                .And(ThePlayerIsInA_, MapInstanceType.RaidInstance)
                .AndAsync(ThePlayerAcceptsTheTeleportTo___, 1, 81L, 33L)
                .Then(ThePlayerShouldNotBeCarriedToAnotherMap)
                .When(ThePlayerIsInA_, MapInstanceType.BaseMapInstance)
                .AndAsync(TheMapTicks)
                .AndAsync(ThePlayerAcceptsTheTeleportTo___, 1, 81L, 33L)
                .Then(ThePlayerShouldBeCarriedOnceTo___, (short)1, (short)81, (short)33)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeleportStepsInARowEachMoveThePlayer()
        {
            await new Spec("Two teleport steps one after the other each move the player")
                .Given(CharacterIsOnRun_LeadingTo___, (short)201, (short)2, (short)72, (short)15)
                .WhenAsync(TheClientReportsRun_, (short)201)
                .AndAsync(ThePlayerAcceptsTheTeleportTo___, 2, 72L, 15L)
                .And(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .AndAsync(TheClientReportsRun_, (short)200)
                .AndAsync(ThePlayerAcceptsTheTeleportTo___, 1, 81L, 33L)
                .Then(ThePlayerShouldBeCarriedOnceTo___, (short)2, (short)72, (short)15)
                .And(ThePlayerShouldBeCarriedOnceTo___, (short)1, (short)81, (short)33)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMinilandRunMovesThePlayerOnce()
        {
            await new Spec("Reporting the Miniland run again and again takes the player there once")
                .Given(ThePlayerHasAMiniland)
                .And(CharacterIsOnRun_LeadingTo___, (short)12, (short)20001, (short)5, (short)8)
                .WhenAsync(TheClientReportsRun_, (short)12)
                .AndAsync(TheClientReportsRun_, (short)12)
                .Then(ThePlayerShouldBeTakenToTheirMinilandAt__, 5, 8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReportOfAnotherRunAsksNothing()
        {
            await new Spec("A run report that is not the current step's run opens no question")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .WhenAsync(TheClientReportsRun_, (short)201)
                .Then(NoPacketShouldBeSent)
                .And(NoTeleportShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayingTheCurrentRunHandsOverItsRewards()
        {
            await new Spec("The client playing the current run step gets what that step gives")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .WhenAsync(TheClientReportsRun_, (short)200)
                .Then(TheRunStepShouldBeRewarded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReportOfAnotherRunGivesNothing()
        {
            await new Spec("A run report that is not the current step's run hands over nothing")
                .Given(CharacterIsOnRun_LeadingTo___, (short)200, (short)1, (short)81, (short)33)
                .WhenAsync(TheClientReportsRun_, (short)201)
                .Then(NothingShouldBeRewarded)
                .ExecuteAsync();
        }

        private void TheRunStepShouldBeRewarded()
        {
            var step = Session.Character.Script.NotNull();
            RunRewardService.Verify(r => r.GiveAsync(It.IsAny<PlayerComponentBundle>(), step), Times.Once);
        }

        private void NothingShouldBeRewarded() =>
            RunRewardService.Verify(r => r.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<ScriptDto>()), Times.Never);

        [TestMethod]
        public async Task ARunWithoutADestinationAsksNothing()
        {
            await new Spec("A run step with no destination, such as one that opens a window, is not answered")
                .Given(CharacterIsOn_StepOneOfScript_, "run", (byte)1)
                .And(NoPacketWasSentYet)
                .WhenAsync(TheClientReportsRun_, (short)0)
                .Then(NoPacketShouldBeSent)
                .And(NoTeleportShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RunningTheCurrentStepWithoutAScriptDoesNothing()
        {
            await new Spec("Running the current step of a character with no script sends nothing")
                .Given(CharacterHasNoScript)
                .WhenAsync(RunningTheCurrentStepAs_, QuestActionType.Achieve)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        private Task GivingUpTheQuestInSlot_(int slot)
        {
            Session.LastPackets.Clear();
            return Service.GiveUpQuestAsync(Session.Character, slot);
        }

        private void CharacterShouldHaveNoQuest()
        {
            Assert.AreEqual(0, Session.Character.Quests.Count);
        }

        private void TheQuestShouldBeCancelledAndTheListSentWithoutIt()
        {
            var sent = Session.LastPackets.ToList();
            Assert.AreEqual(2, sent.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.QuestCancelled }, sent[0]);
            var list = Assert.IsInstanceOfType<QstlistPacket>(sent[1]);
            Assert.AreEqual(0, list.QuestSubPackets.Count);
        }

        private void NoPacketShouldBeSent()
        {
            Assert.AreEqual(0, Session.LastPackets.Count);
        }

        private void CharacterIsOnTalkStepOneOfScript_(byte scriptId)
        {
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = scriptId, ScriptStepId = 1, StepType = "talk" };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { ScriptId = scriptId, ScriptStepId = 2, StepType = "talk" });
            Session.Character.Script = current;
        }

        private void CharacterIsOn_StepOneOfScript_(string stepType, byte scriptId)
        {
            var current = new ScriptDto { Id = Guid.NewGuid(), ScriptId = scriptId, ScriptStepId = 1, StepType = stepType };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { ScriptId = scriptId, ScriptStepId = 2, StepType = "talk" });
            Session.Character.Script = current;
        }

        private Task ThePlayerClosesTheTalk() => Story.CloseTalkAsync(Session.Character);

        private Task TheClientAcknowledgesStep_OfScript_(short stepId, byte scriptId)
        {
            return Story.RunScriptAsync(Session.Character, new ScriptClientPacket
            {
                Type = QuestActionType.Dialog,
                FirstArgument = scriptId,
                SecondArgument = stepId,
            });
        }

        private void CharacterIsOnRun_LeadingTo___(short run, short mapId, short x, short y)
        {
            var current = new ScriptDto
            {
                Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 474, StepType = "run", Argument1 = run,
                TeleportMapId = mapId, TeleportX = x, TeleportY = y
            };
            Scripts.Add(current);
            Scripts.Add(new ScriptDto { ScriptId = 1, ScriptStepId = 480, StepType = "talk" });
            Session.Character.Script = current;
            Session.LastPackets.Clear();
        }

        private Task TheClientReportsRun_(short run) =>
            Story.RunScriptAsync(Session.Character, new ScriptClientPacket { Type = QuestActionType.Achieve, FirstArgument = run });

        private void TheTeleportQuestionTo___ShouldBeSent(int mapId, long x, long y) =>
            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket
                {
                    Type = GuriPacketType.ScriptTeleport, Argument = mapId, VisualId = x, Data = y
                },
                NoPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket
                {
                    Type = GuriPacketType.ScriptTeleportDeclined, IsWrittenWithoutHash = true
                },
                Question = Game18NConstString.TeleportNow
            }, Session.LastPackets.OfType<DlgiPacket>().Single());

        private void ThePlayerHasAMiniland()
        {
            var characterId = Session.Character.CharacterId;
            Minilands.Setup(m => m.GetByCharacterId(characterId))
                .Returns(new Miniland { MapInstanceId = MinilandInstanceId, MinilandMessage = "Welcome" });
        }

        private void ThePlayerShouldBeTakenToTheirMinilandAt__(int x, int y) =>
            MapChange.Verify(m => m.ChangeMapInstanceAsync(Session, MinilandInstanceId, x, y), Times.Once);

        private void ThePlayerShouldNotBeTakenAnywhere() =>
            MapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void ThePlayerStandsUp() => Session.Character.IsAlive = true;

        private Task TheMapTicks() => new StoryTeleportTick(Teleports).TickAsync(Session.Character.MapInstance, World.Clock.GetCurrentInstant());

        private Task ThePlayerAcceptsTheTeleportTo___(int mapId, long x, long y) => Teleports.AcceptAsync(Session.Character, mapId, x, y);

        private void ThePlayerShouldNotBeCarriedToAnotherMap() =>
            MapChange.Verify(m => m.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);

        private void ThePlayerShouldBeCarriedOnceTo___(short mapId, short x, short y) =>
            MapChange.Verify(m => m.ChangeMapAsync(Session, mapId, x, y), Times.Once);

        private void ThePlayerIsDead() => Session.Character.IsAlive = false;

        private void ThePlayerIsInA_(MapInstanceType instance) => Session.Character.MapInstance.MapInstanceType = instance;

        private void TheRunStepShouldBeTheOfferedTeleport() =>
            Assert.AreSame(Session.Character.Script, Session.Character.OfferedScriptTeleport);

        private void NoTeleportShouldBeOffered() =>
            Assert.IsNull(Session.Character.OfferedScriptTeleport);

        private void NoPacketWasSentYet()
        {
            Session.LastPackets.Clear();
        }

        private void OnlyStep_OfScript_ShouldBeStarted(short stepId, byte scriptId)
        {
            var started = Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Quest.ScriptPacket>().ToList();
            Assert.AreEqual(1, started.Count);
            Assert.AreEqual(scriptId, started[0].ScriptId);
            Assert.AreEqual(stepId, started[0].ScriptStepId);
        }

        private void CharacterHasNoScript()
        {
            Session.Character.Script = null;
            Session.LastPackets.Clear();
        }

        private Task RunningTheCurrentStepAs_(QuestActionType type)
        {
            return Story.RunCurrentScriptStepAsync(Session.Character, type);
        }

        private bool _offerResult;

        private void Npc_OffersChapter_FromLevel_(short npcVNum, byte scriptId, byte levelMinimum)
        {
            ScriptOffers.Add(new ScriptOfferDto
            {
                ScriptId = scriptId, NpcVNum = npcVNum, RequiredScriptId = (byte)(scriptId - 1), LevelMinimum = levelMinimum, DialogId = 42,
                MapId = 1
            });
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = scriptId, ScriptStepId = 10, StepType = "talk" });
        }

        private void CharacterIsOnTheLastStepOfChapterOne()
        {
            Scripts.Add(new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 1, StepType = "talk" });
            var last = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 2, StepType = "talk" };
            Scripts.Add(last);
            Session.Character.Script = last;
        }

        private void CharacterIsBackOnStepOneOfChapterOne()
        {
            Session.Character.Script = Scripts.First(s => s.ScriptId == 1 && s.ScriptStepId == 1);
        }

        private async Task TakingChapter_FromNpc_(byte scriptId, short npcVNum)
        {
            _offerResult = await Story.TakeScriptOfferAsync(Session.Character, npcVNum, scriptId);
        }

        private Task TheScriptRuns() => Story.RunScriptAsync(Session.Character);

        private void TheQuestNpcShouldBe_OnMap_AtLevel_(short npcVNum, short mapId, short level) =>
            TheQuestNpcShouldShow(npcVNum, mapId, level);

        private void TheQuestNpcShouldBeCleared_OnMap_AtLevel_(short mapId, short level) =>
            TheQuestNpcShouldShow(null, mapId, level);

        private void TheQuestNpcShouldShow(short? npcVNum, short mapId, short level)
        {
            var groups = new List<QnpcSubPacket> { new() { Unknown0 = npcVNum, Unknown1 = mapId, Unknown2 = level } };
            groups.AddRange(Enumerable.Range(0, 9).Select(_ => new QnpcSubPacket()));
            PacketAssert.AreEqual(new QnpcPacket { SubPackets = groups }, Session.LastPackets.OfType<QnpcPacket>().Last());
        }

        private void ThePlayerShouldBeToldToSearchForNewQuests()
        {
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ClickButtonToSearachNewQuests },
                Session.LastPackets.OfType<MsgiPacket>().Last());
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ClickButtonToSearachNewQuests),
                Session.LastPackets.OfType<SayiPacket>().Last());
        }

        private void ThePlayerShouldBeToldTheyCannotAcceptMoreQuests()
        {
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TooManyQuests),
                Session.LastPackets.OfType<SayiPacket>().Single());
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.TooManyQuests },
                Session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void TheOnlyStepSentShouldBe_OfScript_(short stepId, byte scriptId)
        {
            PacketAssert.AreEqual(new ScriptPacket { ScriptId = scriptId, ScriptStepId = stepId },
                Session.LastPackets.OfType<ScriptPacket>().Single());
        }

        private void NoStepShouldBeSent()
        {
            Assert.IsFalse(Session.LastPackets.OfType<ScriptPacket>().Any());
        }

        private void TheQuestNpcShouldBeSentOnce()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<QnpcPacket>().Count());
        }

        private void NoQuestNpcShouldBeSent()
        {
            Assert.IsFalse(Session.LastPackets.OfType<QnpcPacket>().Any());
        }

        private bool _offered;

        private async Task AskingWhetherNpc_OffersChapter_(short npcVNum, byte scriptId)
        {
            _offered = await Story.CheckScriptOfferAsync(Session.Character, npcVNum, scriptId);
        }

        private void TheChapterShouldBeOffered_(bool expected)
        {
            Assert.AreEqual(expected, _offered);
        }

        private void ThePlayerShouldBeToldTheirLevelIsTooLow()
        {
            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelTooLowToContinue),
                Session.LastPackets.OfType<SayiPacket>().Single());
        }

        private void ThePlayerShouldBeToldToCompleteThePreviousQuest()
        {
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CompletePreviousQuest },
                Session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void ThePlayerShouldBeToldAMainQuestIsUnderway()
        {
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.AlreadyAMainQuest },
                Session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void NoMessageShouldBeSent()
        {
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
        }

        private void TheOfferResultShouldBe_(bool expected)
        {
            Assert.AreEqual(expected, _offerResult);
        }

        private void CharacterShouldBeOnStep_OfScript_(short stepId, byte scriptId)
        {
            Assert.AreEqual<byte?>(scriptId, Session.Character.Script?.ScriptId);
            Assert.AreEqual<short?>(stepId, Session.Character.Script?.ScriptStepId);
        }
    }
}
