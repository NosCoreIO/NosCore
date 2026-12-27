//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.GameObject.Ecs.Extensions;
using ServerDropPacket = NosCore.Packets.ServerPackets.Entities.DropPacket;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class MapBoxHandlerTests
    {
        private const short RegularBox = 1042;
        private const short NormalWood = 2039;
        private const short Stick = 1;
        private const short Filler = 2040;

        private TestWorld World;
        private ClientSession _session;
        private readonly List<RollGeneratedItemDto> _contents = [];
        private readonly Mock<ISessionGroup> _mapSessions = new();
        private Mock<IGameEventDispatcher> _gameEvents;
        private sbyte _boxRare;
        private short _boxes = 1;
        private long _boxId;
        private short _boxX;
        private short _boxY;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            var rolls = DaoMock.Create<RollGeneratedItemDto, short>();
            rolls.Setup(x => x.Where(It.IsAny<Expression<Func<RollGeneratedItemDto, bool>>>())).Returns(() => (_contents).AsAsyncQueryable());
            World.Inject(rolls.Object);
            World.ItemList.Add(new ItemDto
            {
                VNum = RegularBox, Type = NoscorePocketType.Main, ItemType = ItemType.Map, Effect = ItemEffectType.BoxEffect,
                Name = new I18NString { [RegionType.EN] = "Regular Box" }
            });
            World.ItemList.Add(new ItemDto
            {
                VNum = NormalWood, Type = NoscorePocketType.Etc, ItemType = ItemType.Production,
                Name = new I18NString { [RegionType.EN] = "Normal Wood" }
            });
            World.ItemList.Add(new ItemDto
            {
                VNum = Filler, Type = NoscorePocketType.Etc, ItemType = ItemType.Production,
                Name = new I18NString { [RegionType.EN] = "Rough Wood" }
            });
            if (World.ItemList.All(i => i.VNum != Stick))
            {
                World.ItemList.Add(new ItemDto
                {
                    VNum = Stick, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                    Name = new I18NString { [RegionType.EN] = "Wooden Stick" }
                });
            }
        }

        [TestMethod]
        public async Task PickingUpABoxOnTheMapStartsItsBar()
        {
            await new Spec("A box lying on the map is not picked up but starts a two-second bar")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .WhenAsync(TheCharacterPicksItUp)
                .Then(TheBoxBarIsStarted)
                .And(TheBoxStaysOnTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBarRunningOutOpensTheBox()
        {
            await new Spec("Once its bar has run, the box opens where it lies and its contents go to the bag")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheMapIsShownTheBoxOpening)
                .And(TheBagHolds_, NormalWood)
                .And(TheCharacterIsToldTheyReceived_, NormalWood)
                .And(TheBoxIsGoneFromTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFollowUpBeforeTheBarRanOutOpensNothing()
        {
            await new Spec("The bar's follow-up sent before the bar has run opens nothing")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .AndAsync(TheCharacterPicksItUp)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheBoxStaysOnTheMap)
                .And(TheBagDoesNotHold_, NormalWood)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoxHandsItsRarityToTheRewardsThatTakeIt()
        {
            await new Spec("A rare box gives its rarity to a reward marked to take it, as one opened from the bag does")
                .Given(TheBoxHasRarity_, (sbyte)7)
                .And(ABoxHoldingARareRandom_LiesNextToTheCharacter, Stick)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheBagHolds_WithRarity_, Stick, (sbyte)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryRewardIsInTheBagEvenWhenTellingAboutItFails()
        {
            await new Spec("Each reward of an opened box is in the bag before anything about it is sent")
                .Given(ABoxHolding_And_LiesNextToTheCharacter, NormalWood, Filler)
                .And(AnnouncingAReceivedItemFails)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUpWhichFails)
                .Then(TheBagHolds_, NormalWood)
                .And(TheBagHolds_, Filler)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardIsInTheBagBeforeTheMapIsShownTheOpening()
        {
            await new Spec("A reward cannot lose its room in the bag while the opening is shown to the map")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .And(ShowingTheOpeningFillsTheBag)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheBagHolds_, NormalWood)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningAStackOfBoxesOpensOneAndLeavesTheRest()
        {
            await new Spec("Opening a dropped stack of boxes opens one of them and leaves the others on the ground")
                .Given(TheBoxIsAStackOf_, (short)3)
                .And(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheBagHolds_, NormalWood)
                .And(AStackOf_BoxesStillLiesWhereItLay, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardMergedIntoAHeldStackIsAnnouncedWithItsOwnAmount()
        {
            await new Spec("A reward that joins a stack already in the bag is announced with the amount it added")
                .Given(TheBagAlreadyHolds_Of_, (short)998, NormalWood)
                .And(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheReceivedItemIsAnnouncedAs_Of_, (short)1, NormalWood)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptyBoxSaysSoAndGoes()
        {
            await new Spec("A box holding nothing says it is empty and leaves the map")
                .Given(AnEmptyBoxLiesNextToTheCharacter)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheCharacterIsToldTheBoxIsEmpty)
                .And(TheBoxIsGoneFromTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoxWhoseRewardsDoNotFitStaysOnTheGround()
        {
            await new Spec("A box whose rewards have no room in the bag says so and stays where it lies")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .And(TheBagIsFull)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheCharacterIsToldThereIsNoSpace)
                .And(TheBagDoesNotHold_, NormalWood)
                .And(TheBoxStaysOnTheMap)
                .And(NothingIsReceived)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoxIsNotDrawnWhileOneOfItsRewardsHasNoRoom()
        {
            await new Spec("A box one of whose rewards has no room stays shut, so a refusal cannot be used to draw again")
                .Given(ABoxHoldingEither_Or_LiesNextToTheCharacter, Stick, NormalWood)
                .And(TheBagIsFull)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .WhenAsync(TheBarSendsItsFollowUp)
                .Then(TheCharacterIsToldThereIsNoSpace)
                .And(TheBagDoesNotHold_, Stick)
                .And(TheBoxStaysOnTheMap)
                .ExecuteAsync();
        }

        private void ABoxHoldingEither_Or_LiesNextToTheCharacter(short first, short second)
        {
            ABoxHolding_And_LiesNextToTheCharacter(first, second);
            _contents[1].RollGroup = 1;
        }

        [TestMethod]
        public async Task APetLeavesABoxAlone()
        {
            await new Spec("A pet trying to pick up a box neither starts a bar nor opens it")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .WhenAsync(APetPicksItUp)
                .Then(NoBarIsStarted)
                .And(TheBoxStaysOnTheMap)
                .And(TheBagDoesNotHold_, NormalWood)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFollowUpForABoxAlreadyTakenOpensNothing()
        {
            await new Spec("The bar's follow-up for a box that has left the map opens nothing")
                .Given(ABoxHolding_LiesNextToTheCharacter, NormalWood)
                .AndAsync(TheCharacterPicksItUp)
                .And(TheBarRunsOut)
                .And(TheBoxLeavesTheMap)
                .WhenAsync(TheBarSendsItsFollowUpForTheTakenBox)
                .Then(TheBagDoesNotHold_, NormalWood)
                .And(NothingIsReceived)
                .ExecuteAsync();
        }

        private void TheBagIsFull()
        {
            World.FillPocketWith(_session.Character, Filler);
        }

        private void TheCharacterIsToldThereIsNoSpace() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotEnoughSpace },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void NothingIsReceived() =>
            _gameEvents.Verify(e => e.RaiseAsync(It.IsAny<ItemsReceivedEvent>()), Times.Never);

        private Task APetPicksItUp()
        {
            var box = _session.Character.MapInstance.TryGetMapItem(_boxId).NotNull();
            return World.Create<MapBoxHandler>().Handle(new MapItemPickedUpEvent(_session, _boxId, RegularBox, box.Amount,
                box.ItemInstance, new GetPacket { PickerType = VisualType.Npc, PickerId = 1, VisualId = _boxId }));
        }

        private void NoBarIsStarted() => Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());

        private void TheBoxLeavesTheMap()
        {
            _takenBox = _session.Character.MapInstance.TryGetMapItem(_boxId).NotNull().ItemInstance;
            Assert.IsTrue(_session.Character.MapInstance.TryRemoveMapItem(_boxId));
        }

        private IItemInstance? _takenBox;

        private Task TheBarSendsItsFollowUpForTheTakenBox() =>
            World.Create<MapBoxHandler>().Handle(new MapItemPickedUpEvent(_session, _boxId, RegularBox, 1, _takenBox,
                new GetPacket { PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _boxId, IsDelayed = 1 }));

        private void AnEmptyBoxLiesNextToTheCharacter()
        {
            _boxX = _session.Character.PositionX;
            _boxY = _session.Character.PositionY;
            var box = World.GenerateItemProvider().Create(RegularBox, _boxes);
            box.Rare = _boxRare;
            _boxId = World.MapItemProvider.NotNull().Create(_session.Character.MapInstance,
                box, _boxX, _boxY, _session.Character.CharacterId).VisualId;
        }

        private void TheBoxHasRarity_(sbyte rare) => _boxRare = rare;

        private void TheBoxIsAStackOf_(short boxes) => _boxes = boxes;

        private void TheBagAlreadyHolds_Of_(short amount, short vNum) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vNum, amount), _session.Character.CharacterId));

        private void AStackOf_BoxesStillLiesWhereItLay(short boxes)
        {
            var map = _session.Character.MapInstance;
            var rest = map.GetMapItemBundles().Single(i => i.VNum == RegularBox);
            Assert.AreEqual((boxes, _boxX, _boxY), (rest.Amount, rest.PositionX, rest.PositionY));
            PacketAssert.AreEqual(rest.GenerateDrop(), map.LastPackets.OfType<ServerDropPacket>().Single());
        }

        private void TheReceivedItemIsAnnouncedAs_Of_(short amount, short vNum) =>
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<ItemsReceivedEvent>(r => r.VNum == vNum && r.Amount == amount)), Times.Once);

        private void ABoxHoldingARareRandom_LiesNextToTheCharacter(short vNum)
        {
            _contents.Add(new RollGeneratedItemDto
            {
                OriginalItemVNum = RegularBox, ItemGeneratedVNum = vNum, ItemGeneratedAmount = 1, Probability = 1,
                MinimumOriginalItemRare = -2, MaximumOriginalItemRare = 8, IsRareRandom = true
            });
            AnEmptyBoxLiesNextToTheCharacter();
        }

        private void ABoxHolding_And_LiesNextToTheCharacter(short first, short second)
        {
            _contents.Add(new RollGeneratedItemDto
            {
                OriginalItemVNum = RegularBox, ItemGeneratedVNum = first, ItemGeneratedAmount = 1, Probability = 1
            });
            _contents.Add(new RollGeneratedItemDto
            {
                OriginalItemVNum = RegularBox, ItemGeneratedVNum = second, ItemGeneratedAmount = 1, Probability = 1
            });
            AnEmptyBoxLiesNextToTheCharacter();
        }

        private void AnnouncingAReceivedItemFails() =>
            _gameEvents.Setup(e => e.RaiseAsync(It.IsAny<ItemsReceivedEvent>())).ThrowsAsync(new InvalidOperationException());

        private async Task TheBarSendsItsFollowUpWhichFails() =>
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(TheBarSendsItsFollowUp);

        private void ShowingTheOpeningFillsTheBag()
        {
            _session.Character.MapInstance.Sessions = _mapSessions.Object;
            _mapSessions.Setup(s => s.Broadcast(It.Is<IPacket[]>(p => p.OfType<GroundEffectPacket>().Any())))
                .Callback(() =>
                {
                    while (World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                               World.GenerateItemProvider().Create(Filler, 999), _session.Character.CharacterId)) is { Count: > 0 })
                    {
                    }
                })
                .Returns(Task.CompletedTask);
        }

        private void TheBagHolds_WithRarity_(short vNum, sbyte rare) =>
            Assert.AreEqual((short)rare, _session.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == vNum).ItemInstance.Rare);

        private void ABoxHolding_LiesNextToTheCharacter(short vNum)
        {
            _contents.Add(new RollGeneratedItemDto
            {
                OriginalItemVNum = RegularBox, ItemGeneratedVNum = vNum, ItemGeneratedAmount = 1, Probability = 1,
                MinimumOriginalItemRare = -2, MaximumOriginalItemRare = 8
            });
            AnEmptyBoxLiesNextToTheCharacter();
        }

        private Task TheCharacterPicksItUp() => Pick(0);

        private Task TheBarSendsItsFollowUp() => Pick(1);

        private Task Pick(long isDelayed)
        {
            var box = _session.Character.MapInstance.TryGetMapItem(_boxId);
            return World.Create<MapBoxHandler>().Handle(new MapItemPickedUpEvent(_session, _boxId, RegularBox, box?.Amount ?? 0,
                box?.ItemInstance, new GetPacket
                {
                    PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _boxId, IsDelayed = isDelayed
                }));
        }

        private void TheBarRunsOut() => World.Clock.AdvanceMilliseconds(MapBoxHandler.OpenDelay);

        private void TheBoxBarIsStarted() =>
            PacketAssert.AreEqual(new DelayPacket
            {
                Delay = MapBoxHandler.OpenDelay,
                Type = DelayPacketType.OpeningBox,
                Packet = new GetPacket
                {
                    PickerType = VisualType.Player, PickerId = _session.Character.CharacterId, VisualId = _boxId, IsDelayed = 1
                }
            }, _session.LastPackets.OfType<DelayPacket>().Single());

        private void TheMapIsShownTheBoxOpening()
        {
            var map = _session.Character.MapInstance.LastPackets.ToList();
            PacketAssert.AreEqual(new GroundEffectPacket
            {
                Effect = 194, XYCoordinates = "9999", MapX = (ushort)_boxX, MapY = (ushort)_boxY
            }, map.OfType<GroundEffectPacket>().Single());
            PacketAssert.AreEqual(new ServerGetPacket
            {
                VisualType = VisualType.Player, VisualId = _session.Character.CharacterId, ItemId = _boxId
            }, map.OfType<ServerGetPacket>().Single());
        }

        private void TheCharacterIsToldTheyReceived_(short vNum)
        {
            PacketAssert.AreEqual(new IconPacket
            {
                VisualType = VisualType.Player, VisualId = _session.Character.CharacterId, IconType = 1, IconParameter = vNum
            }, _session.LastPackets.OfType<IconPacket>().Single());
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default, Message = Game18NConstString.ItemReceived, ArgumentType = 1, Game18NArguments = { vNum }
            }, _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void TheCharacterIsToldTheBoxIsEmpty() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.BoxIsEmpty },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheBagHolds_(short vNum) =>
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(vNum));

        private void TheBagDoesNotHold_(short vNum) =>
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(vNum));

        private void TheBoxStaysOnTheMap() =>
            Assert.IsNotNull(_session.Character.MapInstance.TryGetMapItem(_boxId));

        private void TheBoxIsGoneFromTheMap() =>
            Assert.IsNull(_session.Character.MapInstance.TryGetMapItem(_boxId));
    }
}
