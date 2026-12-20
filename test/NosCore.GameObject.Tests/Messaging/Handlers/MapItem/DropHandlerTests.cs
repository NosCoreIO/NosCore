//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class DropHandlerTests
    {
        private TestWorld World;
        private const short PickedItem = 1012;
        private const short CollectQuestItem = 1258;

        private ClientSession _session;
        private Mock<IGameEventDispatcher> _gameEvents;
        private MapItemComponentBundle _drop;
        private short _droppedVNum;
        private short _droppedAmount;
        private Mate _pet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            _quests = World.Freeze<Mock<IQuestService>>();
        }

        private Mock<IQuestService> _quests;

        [TestMethod]
        public async Task ACollectQuestsDropGoesToTheQuest()
        {
            await new Spec("A collect quest's drop (1258, quest 3271) is counted for the quest, never "
                    + "reaches the bag, and the get closes the pick-up after the quest's lines")
                .Given(ADropOf_Of_, 1, CollectQuestItem)
                .And(AnOpenQuestCollects_, CollectQuestItem)
                .WhenAsync(PickingItUp)
                .Then(TheQuestShouldCount_, CollectQuestItem)
                .And(TheCharacterShouldCarry_Of_, 0, CollectQuestItem)
                .And(TheDropShouldBeGone)
                .And(NoReceivedItemsShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestItemNoQuestWantsGoesToTheBag()
        {
            await new Spec("A quest item no open quest collects is picked up into the bag")
                .Given(ADropOf_Of_, 1, CollectQuestItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 1, CollectQuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public void AQuestItemShowsTheQuestFlagOnTheGround()
        {
            new Spec("The drop of a quest item (1258) carries the quest flag and an ordinary drop (1097) does not")
                .Given(ADropOf_Of_, 1, CollectQuestItem)
                .Then(TheDropShouldBeFlaggedAsQuestItem_, true)
                .Execute();
        }

        [TestMethod]
        public void AnOrdinaryItemShowsNoQuestFlag()
        {
            new Spec("An ordinary drop carries no quest flag")
                .Given(ADropOf_Of_, 1, PickedItem)
                .Then(TheDropShouldBeFlaggedAsQuestItem_, false)
                .Execute();
        }

        private void AnOpenQuestCollects_(short vNum)
        {
            _quests.Setup(q => q.TakesQuestItem(It.IsAny<PlayerComponentBundle>(), vNum, QuestItemSource.Pickup, null)).Returns(true);
            _quests.Setup(q => q.CountQuestItemAsync(It.IsAny<PlayerComponentBundle>(), vNum, It.IsAny<short>(), QuestItemSource.Pickup, null))
                .Callback(() => _countedBeforeTheGet = !_session.Character.MapInstance.LastPackets.OfType<ServerGetPacket>().Any())
                .ReturnsAsync(true);
        }

        private bool _countedBeforeTheGet;
        private long _dropId;
        private IItemInstance? _dropItem;

        private void TheQuestShouldCount_(short vNum)
        {
            _quests.Verify(q => q.CountQuestItemAsync(It.IsAny<PlayerComponentBundle>(), vNum, 1, QuestItemSource.Pickup, null), Times.Once);
            Assert.IsTrue(_countedBeforeTheGet);
            Assert.AreEqual(1, _session.Character.MapInstance.LastPackets.OfType<ServerGetPacket>().Count());
        }

        private void TheDropShouldBeGone() =>
            Assert.IsNull(_session.Character.MapInstance.TryGetMapItem(_dropId));

        private void NoReceivedItemsShouldBeRaised() =>
            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<ItemsReceivedEvent>()), Times.Never);

        private void TheDropShouldBeFlaggedAsQuestItem_(bool flagged)
        {
            Assert.AreEqual(flagged, _drop.GenerateDrop().IsQuest);
        }

        [TestMethod]
        public async Task PickingUpAnItemAnnouncesIt()
        {
            await new Spec("A drop that lands in the inventory raises the item and amount received")
                .Given(ADropOf_Of_, 3, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 3, PickedItem)
                .And(TheReceivedItemsShouldBeRaised_Of_, 3, PickedItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpThatOverflowsAStackShowsBothSlots()
        {
            await new Spec("A pick-up too big for the stack held fills it and shows the rest in a new slot")
                .Given(ADropOf_Of_, 5, PickedItem)
                .And(TheCharacterHolds_Of_, 997, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 1002, PickedItem)
                .And(TheClientShouldBeShownSlot_With_, 0, 999)
                .And(TheClientShouldBeShownSlot_With_, 1, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetThatCannotFitTheItemSaysTheBagIsFull()
        {
            await new Spec("A pet picking up for a full bag says the inventory is full and is refused the item")
                .Given(ADropOf_Of_, 3, PickedItem)
                .And(TheBagIsFull)
                .WhenAsync(ThePetPicksItUp)
                .Then(TheOwnerShouldBeToldTheInventoryIsFullAndThePetRefused)
                .And(TheDropShouldStayOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithAFullBagIsToldThereIsNoSpace()
        {
            await new Spec("A player picking up for a full bag is told there is no space and the drop stays")
                .Given(ADropOf_Of_, 3, PickedItem)
                .And(TheBagIsFull)
                .WhenAsync(PickingItUpAfterClearingTheLog)
                .Then(TheCharacterShouldOnlyBeToldThereIsNoSpace)
                .And(TheDropShouldStayOnTheMap)
                .And(NoReceivedItemsShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADropAnotherPickerTookFirstIsNotGiven()
        {
            await new Spec("A drop that left the map before the pick-up went through is not given")
                .Given(ADropOf_Of_, 3, PickedItem)
                .And(TheDropLeftTheMap)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 0, PickedItem)
                .And(NoReceivedItemsShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpInTheLandOfDeathIsAnnouncedToTheMap()
        {
            await new Spec("A pick-up in the Land of Death tells the whole map who received which item")
                .Given(ADropOf_Of_, 1, PickedItem)
                .And(TheMapIsTheLandOfDeath)
                .WhenAsync(PickingItUp)
                .Then(TheMapShouldBeTold_Received_, PickedItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpElsewhereIsNotAnnouncedToTheMap()
        {
            await new Spec("A pick-up on an ordinary map is not announced to the map")
                .Given(ADropOf_Of_, 1, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheMapShouldHearNoAnnouncement)
                .ExecuteAsync();
        }

        private Task PickingItUpAfterClearingTheLog()
        {
            _session.LastPackets.Clear();
            return PickingItUp();
        }

        private void TheCharacterShouldOnlyBeToldThereIsNoSpace()
        {
            var sent = _session.LastPackets.ToList();
            Assert.AreEqual(1, sent.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotEnoughSpace },
                sent[0] as MsgiPacket);
        }

        private void TheDropLeftTheMap() => Assert.IsTrue(_session.Character.MapInstance.TryRemoveMapItem(_dropId));

        private void TheMapIsTheLandOfDeath() => _session.Character.MapInstance.MapInstanceType = MapInstanceType.LodInstance;

        private void TheMapShouldBeTold_Received_(short vNum)
        {
            var announcement = _session.Character.MapInstance.LastPackets.OfType<Sayi2Packet>()
                .Single(p => p.Message == Game18NConstString.CharacterHasReceivedItem);
            Assert.AreEqual(SayColorType.Yellow, announcement.Type);
            Assert.AreEqual((byte)13, announcement.ArgumentType);
            CollectionAssert.AreEqual(new object[] { _session.Character.Name, vNum }, announcement.Game18NArguments.ToList());
        }

        private void TheMapShouldHearNoAnnouncement() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<Sayi2Packet>().Any());

        private void TheBagIsFull()
        {
            for (short slot = 0; slot < World.WorldConfiguration.Value.BackpackSize; slot++)
            {
                _session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(
                    World.GenerateItemProvider().Create(PickedItem, 999), _session.Character.CharacterId),
                    NoscorePocketType.Main, slot);
            }
        }

        private Task ThePetPicksItUp()
        {
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.LastPackets.Clear();
            return World.Create<DropHandler>().Handle(new MapItemPickedUpEvent(
                _session, _drop.VisualId, _droppedVNum, _droppedAmount, _drop.ItemInstance,
                new GetPacket { PickerType = VisualType.Npc, PickerId = _pet.MateTransportId, VisualId = _drop.VisualId }));
        }

        private void TheOwnerShouldBeToldTheInventoryIsFullAndThePetRefused()
        {
            var sent = _session.LastPackets.ToList();
            Assert.AreEqual(2, sent.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.FullInventory },
                sent[0] as MsgiPacket);
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.MatePickUpRefused,
                Argument = (uint)VisualType.Npc,
                EntityId = _pet.MateTransportId
            }, sent[1] as GuriPacket);
        }

        private void TheDropShouldStayOnTheMap() =>
            Assert.IsNotNull(_session.Character.MapInstance.TryGetMapItem(_drop.VisualId));

        private void TheCharacterHolds_Of_(int amount, short vNum) =>
            _session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vNum, (short)amount), _session.Character.CharacterId));

        private void TheClientShouldBeShownSlot_With_(int slot, int amount)
        {
            var shown = _session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).OfType<IvnSubPacket>()
                .Last(i => i.Slot == slot);
            Assert.AreEqual(amount, shown.RareAmount);
        }

        private void ADropOf_Of_(int amount, short vNum)
        {
            var item = _session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vNum, (short)amount), _session.Character.CharacterId)).NotNull().First().ItemInstance;
            _drop = _session.Character.MapInstance.PutItem((short)amount, item, _session).NotNull();
            _droppedVNum = vNum;
            _droppedAmount = (short)amount;
            _dropId = _drop.VisualId;
            _dropItem = _drop.ItemInstance;
        }

        private Task PickingItUp() =>
            World.Create<DropHandler>().Handle(new MapItemPickedUpEvent(
                _session, _dropId, _droppedVNum, _droppedAmount, _dropItem,
                new GetPacket { PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _dropId }));

        private void TheCharacterShouldCarry_Of_(int amount, short vNum) =>
            Assert.AreEqual(amount, _session.Character.InventoryService.CountItem(vNum));

        private void TheReceivedItemsShouldBeRaised_Of_(int amount, short vNum) =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.Is<ItemsReceivedEvent>(e => e.VNum == vNum && e.Amount == amount)), Times.Once);
    }
}
