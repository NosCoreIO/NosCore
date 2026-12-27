//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    // The Survivor (6133) closes on a choice: "Save him!" (n_run 303) leads to Ouch! (6087), "He needs
    // to get back to town" (n_run 304) to No Time to Lose! (6111). Both quests require 6133.
    [TestClass]
    public class QuestTalkChoiceHandlerTests
    {
        private const short TheSurvivor = 6133;
        private const short Ouch = 6087;
        private const short NoTimeToLose = 6111;
        private const short GamblingDebts = 6145;
        private const short BitingTheBullet = 6146;
        private const short Negotiations = 6152;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> QuestService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            QuestService = World.Freeze<Mock<IQuestService>>();
            World.Inject(new List<QuestDto>
            {
                new() { QuestId = Ouch, LevelMin = 88, LevelMax = 99, RequiredQuestId = TheSurvivor,
                    OfferedBy = NrunRunnerType.QuestMissingScoutOption1 },
                new() { QuestId = NoTimeToLose, LevelMin = 88, LevelMax = 99, RequiredQuestId = TheSurvivor,
                    OfferedBy = NrunRunnerType.QuestMissingScoutOption2 },
                new() { QuestId = BitingTheBullet, LevelMin = 50, LevelMax = 99, RequiredQuestId = GamblingDebts,
                    OfferedBy = NrunRunnerType.QuestGamblingDebtsPayGold },
                new() { QuestId = Negotiations, LevelMin = 50, LevelMax = 99, RequiredQuestId = GamblingDebts,
                    OfferedBy = NrunRunnerType.QuestGamblingDebtsAskTeodorTopp },
            });
            Session.Character.Level = 90;
        }

        private void Has(short questId, Instant? completedOn, short? requiredQuestId = null) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = questId,
                CompletedOn = completedOn,
                Quest = new GameObject.Services.QuestService.Quest
                {
                    QuestId = questId, RequiredQuestId = requiredQuestId, QuestObjectives = []
                },
            });

        private Task SaveHimAsync() => World.Create<SaveTheWoundedCrusaderHandler>()
            .HandleAsync(Session, Session.Character, new NrunPacket
            {
                Runner = NrunRunnerType.QuestMissingScoutOption1, Type = 0,
                VisualType = VisualType.Player, VisualId = Session.Character.VisualId,
            });

        private Task RushHimAsync() => World.Create<RushTheWoundedCrusaderToTownHandler>()
            .HandleAsync(Session, Session.Character, new NrunPacket
            {
                Runner = NrunRunnerType.QuestMissingScoutOption2, Type = 0,
                VisualType = VisualType.Player, VisualId = Session.Character.VisualId,
            });

        private Task PayRagnarsDebtsAsync() => World.Create<PayRagnarsGamblingDebtsHandler>()
            .HandleAsync(Session, Session.Character, new NrunPacket
            {
                Runner = NrunRunnerType.QuestGamblingDebtsPayGold, Type = 0,
                VisualType = VisualType.Player, VisualId = Session.Character.VisualId,
            });

        private Task AskTeodorAsync() => World.Create<SettleRagnarsGamblingDebtsWithTeodorHandler>()
            .HandleAsync(Session, Session.Character, new NrunPacket
            {
                Runner = NrunRunnerType.QuestGamblingDebtsAskTeodorTopp, Type = 0,
                VisualType = VisualType.Player, VisualId = Session.Character.VisualId,
            });

        private void NothingHandedOut() =>
            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);

        [TestMethod]
        public void TheChoicesAreAnsweredWithoutAnNpcDialog()
        {
            Assert.AreEqual(NrunOrigin.Anywhere, World.Create<SaveTheWoundedCrusaderHandler>().Origin);
            Assert.AreEqual(NrunOrigin.Anywhere, World.Create<RushTheWoundedCrusaderToTownHandler>().Origin);
        }

        [TestMethod]
        public async Task SavingHimHandsOutOuchOnceTheSurvivorIsDone()
        {
            Has(TheSurvivor, World.Clock.GetCurrentInstant());

            await SaveHimAsync();

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, Ouch), Times.Once);
        }

        [TestMethod]
        public async Task RushingHimToTownHandsOutNoTimeToLose()
        {
            Has(TheSurvivor, World.Clock.GetCurrentInstant());

            await RushHimAsync();

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, NoTimeToLose), Times.Once);
        }

        [TestMethod]
        public async Task NothingIsHandedOutWhileTheSurvivorIsHeld()
        {
            Has(TheSurvivor, null);

            await SaveHimAsync();

            NothingHandedOut();
        }

        [TestMethod]
        public async Task TheOtherChoiceIsClosedOnceOneIsTaken()
        {
            Has(TheSurvivor, World.Clock.GetCurrentInstant());
            Has(Ouch, null, TheSurvivor);

            await RushHimAsync();

            NothingHandedOut();
        }

        [TestMethod]
        public async Task PayingRagnarsDebtsFinishesGamblingDebtsAndHandsOutBitingTheBullet()
        {
            Has(GamblingDebts, null);

            await PayRagnarsDebtsAsync();

            QuestService.Verify(q => q.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(),
                It.Is<CharacterQuest>(c => c.QuestId == GamblingDebts)), Times.Once);
            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, BitingTheBullet), Times.Once);
        }

        [TestMethod]
        public async Task AChoiceAskedAgainFinishesItsQuestAgain()
        {
            Has(GamblingDebts, World.Clock.GetCurrentInstant());
            Has(GamblingDebts, null);

            await AskTeodorAsync();

            QuestService.Verify(q => q.CompleteQuestAsync(It.IsAny<PlayerComponentBundle>(),
                It.Is<CharacterQuest>(c => c.QuestId == GamblingDebts && c.CompletedOn == null)), Times.Once);
            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, Negotiations), Times.Once);
        }

        [TestMethod]
        public async Task AskingTeodorHandsOutNegotiations()
        {
            Has(GamblingDebts, null);

            await AskTeodorAsync();

            QuestService.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, Negotiations), Times.Once);
        }

        [TestMethod]
        public async Task RagnarsDebtsNeedGamblingDebts()
        {
            await PayRagnarsDebtsAsync();

            NothingHandedOut();
        }

        [TestMethod]
        public async Task RagnarsDebtsAreSettledOnlyOnce()
        {
            Has(GamblingDebts, World.Clock.GetCurrentInstant());
            Has(BitingTheBullet, null, GamblingDebts);

            await AskTeodorAsync();

            NothingHandedOut();
        }
    }
}
