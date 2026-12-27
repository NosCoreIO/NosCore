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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class SoundFlowerServiceTests
    {
        private const short FlowerQuestId = 5981;

        private const short Fitting = 214;

        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> Quests;
        private readonly List<QuestDto> QuestList = new()
        {
            new QuestDto { QuestId = 1, QuestType = QuestType.Hunt },
        };
        private bool Started;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Quests = World.Freeze<Mock<IQuestService>>();
            World.Inject(QuestList);
        }

        [TestMethod]
        public async Task AFlowerQuestIsStarted()
        {
            await new Spec("A Sound Flower starts the flower quest")
                .Given(TheQuestDataHasAFlowerQuest)
                .And(TheQuestCanBeTaken_, true)
                .WhenAsync(StartingTheFlowerQuest)
                .Then(TheFlowerQuestIsStarted)
                .And(TheFlowerIsSpent_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestTheCharacterCannotTakeKeepsTheFlower()
        {
            await new Spec("A flower quest the character cannot take, for want of level or because it is held, leaves the flower")
                .Given(TheQuestDataHasAFlowerQuest)
                .And(TheQuestCanBeTaken_, false)
                .WhenAsync(StartingTheFlowerQuest)
                .Then(TheFlowerIsSpent_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAFlowerQuestNothingStarts()
        {
            await new Spec("Without a flower quest in the quest data no quest starts")
                .Given(TheQuestCanBeTaken_, true)
                .WhenAsync(StartingTheFlowerQuest)
                .Then(NoQuestIsStarted)
                .And(TheFlowerIsSpent_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOfferedFlowerWaitsInTheFirstFreeSlot()
        {
            await new Spec("A Sound Flower offered to the character waits in the lowest free slot as a group that names no quest")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)18, (byte)21)
                .And(TheCharacterHoldsAQuestInSlot_, (byte)0)
                .WhenAsync(OfferingAFlower)
                .Then(TheQuestWindowShowsUnopenedFlowersIn_, new byte[] { 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlowerNeverTakesTheFifthSlot()
        {
            await new Spec("With the first four slots taken no flower is offered")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)18, (byte)21)
                .And(TheFirstFourSlotsAreTaken)
                .WhenAsync(OfferingAFlower)
                .Then(NoFlowerIsOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlowerNoQuestSuitsIsNotOffered()
        {
            await new Spec("No flower is offered when every quest it could hold is for another level or already held")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)22, (byte)25)
                .WhenAsync(OfferingAFlower)
                .Then(NoFlowerIsOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoFlowersNeverHoldTheSameQuest()
        {
            await new Spec("A second flower is not offered while the only fitting quest waits in the first")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)18, (byte)21)
                .AndAsync(OfferingAFlower)
                .WhenAsync(OfferingAFlower)
                .Then(TheQuestWindowShowsUnopenedFlowersIn_, new byte[] { 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningAnOfferedFlowerPutsItsQuestInTheSameSlot()
        {
            await new Spec("Opening a waiting flower starts its quest in that slot and shows it, and the flower is gone")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)18, (byte)21)
                .AndAsync(OfferingAFlower)
                .WhenAsync(OpeningTheFlowerInSlot_, 0)
                .Then(TheQuestIsHeldInSlotZeroAndShown)
                .And(TheQuestWindowShowsUnopenedFlowersIn_, Array.Empty<byte>())
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-1)]
        [DataRow(256)]
        public async Task OpeningASlotWithoutAFlowerDoesNothing(int slot)
        {
            await new Spec("Opening a slot where no flower waits starts nothing")
                .Given(AFlowerCanHold_ForLevels_To_, Fitting, (byte)1, (byte)99)
                .WhenAsync(OpeningTheFlowerInSlot_, slot)
                .Then(NoFlowerIsOffered)
                .And(TheCharacterHoldsNoQuest)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlowerQuestDoneOnceCanBeHeldAgain()
        {
            await new Spec("A flower can hold a quest the character has already done, which is never listed as done")
                .Given(TheCharacterIsLevel_, (byte)21)
                .And(AFlowerCanHold_ForLevels_To_, Fitting, (byte)18, (byte)21)
                .AndAsync(OfferingAFlower)
                .AndAsync(OpeningTheFlowerInSlot_, 0)
                .And(TheQuestIsDone)
                .WhenAsync(OfferingAFlower)
                .Then(TheQuestWindowShowsUnopenedFlowersIn_, new byte[] { 0 })
                .And(TheQuestIsNotListedAsDone)
                .ExecuteAsync();
        }

        private void TheCharacterIsLevel_(byte level) => Session.Character.Level = level;

        private void AFlowerCanHold_ForLevels_To_(short questId, byte minimum, byte maximum) =>
            QuestList.Add(new QuestDto
            {
                QuestId = questId, QuestType = QuestType.Hunt, LevelMin = minimum, LevelMax = maximum, IsSoundFlowerOffer = true,
            });

        private void TheCharacterHoldsAQuestInSlot_(byte slot) =>
            Session.Character.Quests.TryAdd(Guid.NewGuid(), new CharacterQuest
            {
                QuestId = (short)(1000 + slot), Slot = slot,
                Quest = new Quest { QuestId = (short)(1000 + slot), QuestObjectives = [] },
            });

        private void TheFirstFourSlotsAreTaken()
        {
            for (byte slot = 0; slot < 4; slot++)
            {
                TheCharacterHoldsAQuestInSlot_(slot);
            }
        }

        private SoundFlowerService Service()
        {
            World.Inject<IQuestCatalog>(new QuestCatalog(QuestList, [], new NpcTalkButtonCatalog([])));
            return World.Create<SoundFlowerService>();
        }

        private Task OfferingAFlower() => Service().OfferFlowerQuestAsync(Session.Character);

        private Task OpeningTheFlowerInSlot_(int slot)
        {
            Session.LastPackets.Clear();
            return Service().OpenOfferedFlowerAsync(Session.Character, slot);
        }

        private void TheQuestIsDone() => Session.Character.Quests.Values.Single().CompletedOn = World.Clock.GetCurrentInstant();

        private void TheQuestIsNotListedAsDone() =>
            Assert.IsFalse(Session.Character.Quests.Values.Single(q => q.QuestId == Fitting).IsDoneAt(World.Clock.GetCurrentInstant()));

        private void TheQuestWindowShowsUnopenedFlowersIn_(byte[] slots) =>
            CollectionAssert.AreEqual(slots, Session.Character.GenerateQuestPacket().QuestSubPackets
                .Where(q => q.QuestId == 0).Select(q => q.QuestSlot).ToArray());

        private void NoFlowerIsOffered()
        {
            Assert.IsEmpty(Session.Character.SoundFlowerOffers);
            Assert.IsFalse(Session.LastPackets.OfType<QstlistPacket>().Any());
        }

        private void TheCharacterHoldsNoQuest() => Assert.IsEmpty(Session.Character.Quests);

        private void TheQuestIsHeldInSlotZeroAndShown()
        {
            var held = Session.Character.Quests.Values.Single();
            Assert.AreEqual(Fitting, held.QuestId);
            PacketAssert.AreEqual(new QstiPacket(new QuestSubPacket
            {
                QuestSlot = 0, QuestId = Fitting, QuestType = QuestType.Hunt, ObjectivesCompleted = true, QuestToShowInfo = true,
            }), Session.LastPackets.Single());
        }

        private void TheQuestDataHasAFlowerQuest() =>
            QuestList.Add(new QuestDto { QuestId = FlowerQuestId, QuestType = QuestType.FlowerQuest });

        private void TheQuestCanBeTaken_(bool taken) =>
            Quests.Setup(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, FlowerQuestId))
                .ReturnsAsync(taken);

        private async Task StartingTheFlowerQuest() =>
            Started = await World.Create<SoundFlowerService>().StartFlowerQuestAsync(Session.Character);

        private void TheFlowerQuestIsStarted() =>
            Quests.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), QuestActionType.Achieve, FlowerQuestId), Times.Once);

        private void NoQuestIsStarted() =>
            Quests.Verify(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()), Times.Never);

        private void TheFlowerIsSpent_(bool spent) => Assert.AreEqual(spent, Started);
    }
}
