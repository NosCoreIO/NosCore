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
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class DialogQuestOfferHandlerTests
    {
        private const NrunRunnerType Engineer = NrunRunnerType.GetDailyQuestAkamurMerchantMilitaryEngineerEliminateMonsters;
        private const short EngineerDialog = 300;
        private const short DiggerDialog = 9700;
        private const short FoxHuntDialog = 9701;
        private const short FroxDialog = 9702;
        private const short SantaDialog = 9703;
        private const short GrahamDialog = 9704;
        private const short RagnarDialog = 9705;
        private const short FriggDialog = 9706;
        private const short BarniDialog = 9707;
        private const short GamblingDebtsTalk = 3020;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> QuestService;
        private Mock<IRandomProvider> Random;
        private readonly List<QuestDto> Quests =
        [
            new() { QuestId = 5515, IsDaily = true, LevelMin = 81, LevelMax = 99, OfferedBy = Engineer },
            new() { QuestId = 5905, IsDaily = true, LevelMin = 85, LevelMax = 99, OfferedBy = Engineer },
            new() { QuestId = 5906, IsDaily = true, LevelMin = 85, LevelMax = 99, OfferedBy = Engineer },
            new() { QuestId = 5514, IsDaily = true, LevelMin = 81, LevelMax = 99,
                OfferedBy = NrunRunnerType.GetDailyQuestSerizardIceFlowerOil },
            new() { QuestId = 6036, LevelMin = 20, LevelMax = 99, OfferedBy = NrunRunnerType.GetQuestGingsengDagger },
            new() { QuestId = 6004, LevelMin = 20, LevelMax = 99, OfferedBy = NrunRunnerType.GetQuestFoxHunt },
            new() { QuestId = 7724, IsDaily = true, LevelMin = 65, LevelMax = 99, RequiredQuestId = 7163,
                OfferedBy = NrunRunnerType.GetDailyQuestReturnOfTheMelonLord },
            new() { QuestId = 2224, IsDaily = true, LevelMin = 50, LevelMax = 61,
                OfferedBy = NrunRunnerType.OldGetQuestChristmasEliminateMonsters },
            new() { QuestId = 2225, IsDaily = true, LevelMin = 50, LevelMax = 61,
                OfferedBy = NrunRunnerType.OldGetQuestChristmasEliminateMonsters },
            new() { QuestId = 2234, IsDaily = true, LevelMin = 67, LevelMax = 99,
                OfferedBy = NrunRunnerType.OldGetQuestChristmasEliminateMonsters },
            new() { QuestId = 6077, LevelMin = 88, LevelMax = 99, RequiredQuestId = 6072,
                OfferedBy = NrunRunnerType.GetQuestMissingScout },
            new() { QuestId = 6166, LevelMin = 80, LevelMax = 99, OfferedBy = NrunRunnerType.GetQuestFromRagnar, NextQuestId = 6167 },
            new() { QuestId = 6167, LevelMin = 80, LevelMax = 99, RequiredQuestId = 6166 },
            new() { QuestId = 6208, LevelMin = 80, LevelMax = 99, RequiredQuestId = 6207,
                OfferedBy = NrunRunnerType.GetQuestFromFrigg },
            new() { QuestId = 6134, LevelMin = 50, LevelMax = 99, OfferedBy = NrunRunnerType.GetQuestBarnisSoul, NextQuestId = 6145 },
            new() { QuestId = 6145, LevelMin = 50, LevelMax = 99, RequiredQuestId = 6134, StartDialogId = GamblingDebtsTalk },
            new() { QuestId = 6146, LevelMin = 50, LevelMax = 99, RequiredQuestId = 6145,
                OfferedBy = NrunRunnerType.QuestGamblingDebtsPayGold, NextQuestId = 6147 },
            new() { QuestId = 6147, LevelMin = 50, LevelMax = 99, RequiredQuestId = 6146 },
            new() { QuestId = 6152, LevelMin = 50, LevelMax = 99, RequiredQuestId = 6145,
                OfferedBy = NrunRunnerType.QuestGamblingDebtsAskTeodorTopp },
        ];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Clock.Reset(ServerTime.At(2026, 12, 2, 2, 0));
            Session = await World.CreateSessionAsync();
            QuestService = World.Freeze<Mock<IQuestService>>();
            Random = World.Freeze<Mock<IRandomProvider>>();
            Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int min, int max) => max - 1);
            World.Inject(Quests);
            World.Inject<INpcTalkButtonCatalog>(new NpcTalkButtonCatalog([
                new NpcTalkButtonDto { DialogId = GamblingDebtsTalk, Runner = NrunRunnerType.QuestGamblingDebtsPayGold },
                new NpcTalkButtonDto { DialogId = GamblingDebtsTalk, Runner = NrunRunnerType.QuestGamblingDebtsAskTeodorTopp },
            ]));
            World.UseReal<IQuestCatalog, QuestCatalog>();
            Session.Character.Level = 90;
        }

        private NpcComponentBundle NpcWithDialog(int npcId, short dialog)
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            return new NpcComponentBundle(map.EcsWorld.CreateNpc(npcId, new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, map,
                1, 1, 0, 1, 1, false, false, dialog, 0, 0, null), map.EcsWorld);
        }

        private Task AskAsync() => AskAsync(NpcWithDialog(1, EngineerDialog));

        private Task AskAsync(NpcComponentBundle npc) => World.Create<DialogQuestOfferHandler>()
            .HandleAsync(Session, npc, new NrunPacket { Runner = Engineer, VisualType = VisualType.Npc, VisualId = npc.VisualId });

        private void Holds(short questId, Instant? completedOn) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = questId,
                CompletedOn = completedOn,
                Quest = new GameObject.Services.QuestService.Quest
                {
                    QuestId = questId, IsDaily = true, OfferedBy = Engineer, QuestObjectives = []
                },
            });

        private void Offered(short questId) =>
            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, questId), Times.Once);

        [TestMethod]
        public async Task TheNpcHandsOutOneOfItsOwnQuests()
        {
            await AskAsync();

            Offered(5906);
        }

        [TestMethod]
        public async Task OnlyTheQuestsTheLevelAllowsAreDrawn()
        {
            Session.Character.Level = 82;

            await AskAsync();

            Offered(5515);
        }

        [TestMethod]
        public async Task AQuestDoneTodayStandsForTheWholeNpc()
        {
            Holds(5905, World.Clock.GetCurrentInstant() - Duration.FromHours(1));

            await AskAsync();

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(),
                It.IsAny<short>()), Times.Never);
            var said = Session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.DailyQuestAlredyCompleted, said.Message);
            Assert.AreEqual(SayColorType.Yellow, said.Type);
        }

        [TestMethod]
        public async Task AQuestStillHeldStandsForTheWholeNpc()
        {
            Holds(5515, null);

            await AskAsync();

            Offered(5515);
            var said = Session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AlreadyCompletingSameQuestType, said.Message);
            Assert.AreEqual(SayColorType.Yellow, said.Type);
        }

        [TestMethod]
        public async Task AskingFinishesAHeldQuestWhoseGoalIsMetWithoutARefusal()
        {
            Holds(5515, null);
            QuestService.Setup(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, 5515))
                .Callback(() => Session.Character.Quests.Values.Single().ObjectivesCompletedOn = World.Clock.GetCurrentInstant())
                .ReturnsAsync(false);

            await AskAsync();

            Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task TheNextDayTheNpcDrawsAgain()
        {
            Holds(5905, World.Clock.GetCurrentInstant() - Duration.FromHours(3));

            await AskAsync();

            Offered(5906);
        }

        [TestMethod]
        public async Task AStoryButtonHandsOutItsOneQuest()
        {
            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(2, DiggerDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestGingsengDagger });

            Offered(6036);
        }

        [TestMethod]
        public async Task AnAcceptButtonSentWithoutArgumentHandsOutItsQuest()
        {
            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(5, FoxHuntDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestFoxHunt, Type = 0 });

            Offered(6004);
        }

        [TestMethod]
        public async Task ADailyQuestWaitsForTheQuestBeforeIt()
        {
            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(6, FroxDialog), new NrunPacket { Runner = NrunRunnerType.GetDailyQuestReturnOfTheMelonLord });

            RefusedUntilTheQuestBeforeIsDone();
        }

        [TestMethod]
        public async Task ADailyQuestIsHandedOutOnceTheQuestBeforeItIsDone()
        {
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 7163,
                CompletedOn = World.Clock.GetCurrentInstant() - Duration.FromDays(3),
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 7163, QuestObjectives = [] },
            });

            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(6, FroxDialog), new NrunPacket { Runner = NrunRunnerType.GetDailyQuestReturnOfTheMelonLord });

            Offered(7724);
        }

        [TestMethod]
        public async Task ATooLowPlayerIsStillAnsweredByTheQuestService()
        {
            Session.Character.Level = 50;

            await AskAsync();

            Offered(5515);
        }

        [TestMethod]
        public async Task SantaClausHandsOutAHuntOfThePlayersLevelRange()
        {
            Session.Character.Level = 55;

            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(7, SantaDialog), new NrunPacket { Runner = NrunRunnerType.OldGetQuestChristmasEliminateMonsters });

            Offered(2225);
        }

        [TestMethod]
        public async Task GrahamsMissingScoutWaitsForTheLastAngelsVsDemonsQuest()
        {
            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(8, GrahamDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestMissingScout });

            RefusedUntilTheQuestBeforeIsDone();
        }

        [TestMethod]
        public async Task GrahamsMissingScoutHandsOutMissingPatrolOnceTheQuestBeforeIsDone()
        {
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 6072,
                CompletedOn = World.Clock.GetCurrentInstant() - Duration.FromHours(2),
                Quest = new GameObject.Services.QuestService.Quest { QuestId = 6072, QuestObjectives = [] },
            });

            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, NpcWithDialog(8, GrahamDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestMissingScout });

            Offered(6077);
        }

        [TestMethod]
        public async Task RagnarHandsOutTheLegendBegins()
        {
            var ragnar = NpcWithDialog(9, RagnarDialog);

            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, ragnar, new NrunPacket { Runner = NrunRunnerType.GetQuestFromRagnar });

            Offered(6166);
        }

        [TestMethod]
        public async Task ALineGivenUpAfterItsFirstQuestGoesOnWhereItStopped()
        {
            HasDone(6166);

            await AskRagnarAsync();

            Retaken(6167);
        }

        [TestMethod]
        public async Task AChoiceGivenUpIsAskedAgain()
        {
            HasDone(6134);
            HasDone(6145);

            await AskBarniAsync();

            Retaken(6145);
        }

        [TestMethod]
        public async Task ALineGivenUpAfterAChoiceGoesOnWhereItStopped()
        {
            HasDone(6134);
            HasDone(6145);
            HasDone(6146);

            await AskBarniAsync();

            Retaken(6147);
        }

        [TestMethod]
        public async Task AChoiceMadeIsNotAskedAgain()
        {
            HasDone(6134);
            HasDone(6145);
            HasDone(6152);
            Session.Character.Quests.Values.Single(q => q.QuestId == 6152).CompletedOn = null;

            await AskBarniAsync();

            RefusedAsAlreadyDone();
        }

        [TestMethod]
        public async Task AFinishedLineIsNotOfferedAgain()
        {
            HasDone(6166);
            HasDone(6167);

            await AskRagnarAsync();

            RefusedAsAlreadyDone();
        }

        [TestMethod]
        public async Task ALineHeldFurtherOnIsNotOfferedAgain()
        {
            HasDone(6166);
            HasDone(6167);
            Session.Character.Quests.Values.Single(q => q.QuestId == 6167).CompletedOn = null;

            await AskRagnarAsync();

            RefusedAsAlreadyDone();
        }

        private void RefusedAsAlreadyDone() => RefusedWith(Game18NConstString.SubQuestDone);

        private void RefusedUntilTheQuestBeforeIsDone() => RefusedWith(Game18NConstString.CompletePreviousQuest);

        private void RefusedWith(Game18NConstString reason)
        {
            QuestService.VerifyNoOtherCalls();
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, reason),
                Session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void Retaken(short questId) =>
            QuestService.Verify(q => q.RetakeQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, questId), Times.Once);

        private Task AskBarniAsync() => World.Create<DialogQuestOfferHandler>()
            .HandleAsync(Session, NpcWithDialog(10, BarniDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestBarnisSoul });

        private Task AskRagnarAsync() => World.Create<DialogQuestOfferHandler>()
            .HandleAsync(Session, NpcWithDialog(9, RagnarDialog), new NrunPacket { Runner = NrunRunnerType.GetQuestFromRagnar });

        private void HasDone(short questId)
        {
            var quest = new GameObject.Services.QuestService.Quest { QuestId = questId, QuestObjectives = [] };
            GameObject.Mapping.GameObjectMapper.CopyTo(Quests.Single(q => q.QuestId == questId), quest);
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = questId, CompletedOn = World.Clock.GetCurrentInstant() - Duration.FromDays(3), Quest = quest,
            });
        }

        [TestMethod]
        public async Task FriggWaitsForTheRift()
        {
            var frigg = NpcWithDialog(10, FriggDialog);

            await World.Create<DialogQuestOfferHandler>()
                .HandleAsync(Session, frigg, new NrunPacket { Runner = NrunRunnerType.GetQuestFromFrigg });

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);
        }
    }
}
