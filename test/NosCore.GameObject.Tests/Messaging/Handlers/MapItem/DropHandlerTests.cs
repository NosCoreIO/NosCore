//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Audit;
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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.QuestService;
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
        private const short LilyOfPurity = 1113;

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

        private void The_Of_ShouldBeRecorded(PlayerActionType type, int amount) =>
            Assert.AreEqual(1, World.RecordedActions().Count(r => r.CharacterId == _session.Character.CharacterId
                && r.Action.Type == type && r.Action.ItemVNum == PickedItem && r.Action.Amount == amount && r.Action.ItemInstanceId != null));

        private void NothingShouldBeRecorded() => Assert.AreEqual(0, World.RecordedActions().Count);

        [TestMethod]
        public async Task ACollectQuestsDropGoesToTheQuest()
        {
            await new Spec("A collect quest's drop (1258, quest 3271) is counted for the quest, never "
                    + "reaches the bag, and the get closes the pick-up after the quest's lines")
                .GivenAsync(ADropOf_Of_, 1, CollectQuestItem)
                .And(AnOpenQuestCollects_, CollectQuestItem)
                .WhenAsync(PickingItUp)
                .Then(TheQuestShouldCount_, CollectQuestItem)
                .And(TheCharacterShouldCarry_Of_, 0, CollectQuestItem)
                .And(TheDropShouldBeGone)
                .And(NoReceivedItemsShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpecialCollectQuestsMapItemGoesToTheQuest()
        {
            await new Spec("A Lily of Purity, a map item, is counted for the quest and leaves the ground")
                .Given(AQuestDropOf_, LilyOfPurity)
                .And(AnOpenQuestCollects_, LilyOfPurity)
                .WhenAsync(PickingItUp)
                .Then(TheQuestShouldCount_, LilyOfPurity)
                .And(TheCharacterShouldCarry_Of_, 0, LilyOfPurity)
                .And(TheDropShouldBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestDropBeyondTheQuestsCountIsTakenWithoutReachingTheBag()
        {
            await new Spec("A quest drop picked up once its count is full leaves the ground and reaches neither the bag nor the quest")
                .Given(AQuestDropOf_, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 0, PickedItem)
                .And(TheDropShouldBeGone)
                .And(NoReceivedItemsShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuestDropCountsForThePartyOfWhoeverPicksItUp()
        {
            await new Spec("A quest drop picked up by one party member is counted for the other as well")
                .GivenAsync(APartyMemberOnTheMap)
                .And(AQuestDropOf_, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheQuestsOfBothShouldCount_, PickedItem)
                .ExecuteAsync();
        }

        private ClientSession _member;

        private async Task APartyMemberOnTheMap()
        {
            _member = await World.CreateSessionAsync();
            _member.Character.MapInstance = _session.Character.MapInstance;
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _session.Character.JoinGroup(party);
            _member.Character.JoinGroup(party);
        }

        private void TheQuestsOfBothShouldCount_(short vNum)
        {
            CollectionAssert.AreEquivalent(new[] { _session.Character.CharacterId, _member.Character.CharacterId },
                _quests.Invocations.Where(i => i.Method.Name == nameof(IQuestService.CountQuestItemAsync) && Equals(i.Arguments[1], vNum))
                    .Select(i => i.Arguments[0]).OfType<PlayerComponentBundle>().Select(c => c.CharacterId).ToArray());
        }

        [TestMethod]
        public async Task AQuestItemNoQuestWantsGoesToTheBag()
        {
            await new Spec("A quest item no open quest collects is picked up into the bag")
                .GivenAsync(ADropOf_Of_, 1, CollectQuestItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 1, CollectQuestItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public void ADropMadeForAQuestShowsTheQuestFlag()
        {
            new Spec("An item that falls for a quest carries the quest flag, whatever kind of item it is")
                .Given(AQuestDropOf_, PickedItem)
                .Then(TheDropShouldBeFlaggedAsQuestItem_, true)
                .Execute();
        }

        [TestMethod]
        public async Task AnOrdinaryItemShowsNoQuestFlag()
        {
            await new Spec("An ordinary drop carries no quest flag")
                .GivenAsync(ADropOf_Of_, 1, PickedItem)
                .Then(TheDropShouldBeFlaggedAsQuestItem_, false)
                .ExecuteAsync();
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
        private bool _dropForQuest;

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
                .GivenAsync(ADropOf_Of_, 3, PickedItem)
                .WhenAsync(PickingItUp)
                .Then(TheCharacterShouldCarry_Of_, 3, PickedItem)
                .And(TheReceivedItemsShouldBeRaised_Of_, 3, PickedItem)
                .And(The_Of_ShouldBeRecorded, PlayerActionType.ItemPickedUp, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpThatOverflowsAStackShowsBothSlots()
        {
            await new Spec("A pick-up too big for the stack held fills it and shows the rest in a new slot")
                .GivenAsync(ADropOf_Of_, 5, PickedItem)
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
                .GivenAsync(ADropOf_Of_, 3, PickedItem)
                .And(TheBagIsFull)
                .WhenAsync(ThePetPicksItUp)
                .Then(TheOwnerShouldBeToldTheInventoryIsFullAndThePetRefused)
                .And(NothingShouldBeRecorded)
                .And(TheDropShouldStayOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithAFullBagIsToldThereIsNoSpace()
        {
            await new Spec("A player picking up for a full bag is told there is no space and the drop stays")
                .GivenAsync(ADropOf_Of_, 3, PickedItem)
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
                .GivenAsync(ADropOf_Of_, 3, PickedItem)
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
                .GivenAsync(ADropOf_Of_, 1, PickedItem)
                .And(TheMapIsTheLandOfDeath)
                .WhenAsync(PickingItUp)
                .Then(TheMapShouldBeTold_Received_, PickedItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APickUpElsewhereIsNotAnnouncedToTheMap()
        {
            await new Spec("A pick-up on an ordinary map is not announced to the map")
                .GivenAsync(ADropOf_Of_, 1, PickedItem)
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
                World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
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
                new GetPacket { PickerType = VisualType.Npc, PickerId = _pet.MateTransportId, VisualId = _drop.VisualId }, _drop.ForQuest));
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
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vNum, (short)amount), _session.Character.CharacterId));

        private void TheClientShouldBeShownSlot_With_(int slot, int amount)
        {
            var shown = _session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).OfType<IvnSubPacket>()
                .Last(i => i.Slot == slot);
            Assert.AreEqual(amount, shown.RareAmount);
        }

        private async Task ADropOf_Of_(int amount, short vNum)
        {
            var item = World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vNum, (short)amount), _session.Character.CharacterId)).NotNull().First();
            _drop = (await World.Create<ItemDropService>().PutItemAsync(_session, item, (short)amount)).NotNull();
            _droppedVNum = vNum;
            _droppedAmount = (short)amount;
            _dropId = _drop.VisualId;
            (_dropItem, _dropForQuest) = (_drop.ItemInstance, _drop.ForQuest);
        }

        private void AQuestDropOf_(short vNum)
        {
            _drop = World.Create<MapItemGenerationService>().Create(_session.Character.MapInstance,
                World.GenerateItemProvider().Create(vNum, 1), 0, 0, _session.Character.CharacterId, forQuest: true);
            (_droppedVNum, _droppedAmount, _dropId) = (vNum, 1, _drop.VisualId);
            (_dropItem, _dropForQuest) = (_drop.ItemInstance, _drop.ForQuest);
        }

        private Task PickingItUp() =>
            World.Create<DropHandler>().Handle(new MapItemPickedUpEvent(
                _session, _dropId, _droppedVNum, _droppedAmount, _dropItem,
                new GetPacket { PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _dropId }, _dropForQuest));

        private void TheCharacterShouldCarry_Of_(int amount, short vNum) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(vNum));

        private void TheReceivedItemsShouldBeRaised_Of_(int amount, short vNum) =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.Is<ItemsReceivedEvent>(e => e.VNum == vNum && e.Amount == amount)), Times.Once);
    }
}
