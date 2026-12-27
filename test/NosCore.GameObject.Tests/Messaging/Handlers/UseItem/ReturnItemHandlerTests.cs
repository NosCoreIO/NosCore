//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using System;
using NosCore.GameObject.Ecs;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class ReturnItemHandlerTests
    {
        private TestWorld World;
        private const short ItemVNum = 2070;
        private const short SunsetTeleport = 2188;
        private ClientSession _session;
        private Mock<IRespawnService> _respawnService;
        private Mock<IMapChangeService> _mapChangeService;
        private ReturnItemHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.BaseMapInstance;
            _respawnService = World.Freeze<Mock<IRespawnService>>();
            _mapChangeService = World.Freeze<Mock<IMapChangeService>>();
            _respawnService.Setup(x => x.ResolveRespawnMapTypeId(It.IsAny<short>())).Returns(RespawnType.DefaultAct1);
            _respawnService.Setup(x => x.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), It.IsAny<RespawnType?>()))
                .Returns(((short)1, (short)80, (short)116));
            _handler = World.Create<ReturnItemHandler>();
        }

        [TestMethod]
        public async Task OtherTeleportItemIsIgnored()
        {
            await new Spec("Return handler ignores the Bell of Sweet Home")
                .Given(ItemInInventory_, TeleportEffectValue.Miniland)
                .WhenAsync(UsingItemWithMode_, (byte)2)
                .Then(NoPacketShouldBeSent)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SunsetTeleportStartsTheBarWithoutAQuestion()
        {
            await new Spec("Sunset Teleport starts a five-second bar without asking to save a return point")
                .Given(ASunsetTeleportInTheBag)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(TheSunsetBarShouldStart)
                .And(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SunsetTeleportTakesThePlayerToTheCliffOnce()
        {
            await new Spec("When the bar finishes the player lands on Sunset Cliff and the used slot clears on arrival")
                .Given(ASunsetTeleportInTheBag)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)1)
                .AndAsync(UsingItemWithMode_, (byte)1)
                .Then(ThePlayerShouldArriveAtTheCliff)
                .And(ItemShouldBeConsumed)
                .And(ReturnPointShouldNotBeSaved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SunsetTeleportNeedsTheItemWhenTheBarFinishes()
        {
            ASunsetTeleportInTheBag();
            await UsingItemWithMode_(0);
            TheBarRuns_Milliseconds(5000);
            Assert.IsTrue(_session.Character.Inventory.TryConsume(_item, 1));

            await UsingItemWithMode_(1);

            NoMapChange();
            ItemShouldBeConsumed();
        }

        [TestMethod]
        public async Task SunsetTeleportReturnsTheItemWhenTheMapCloses()
        {
            ASunsetTeleportInTheBag();
            _mapChangeService.Setup(m => m.TryChangeMapAsync(_session, TestWorld.ShopMapId, 12, 25)).ReturnsAsync(false);
            await UsingItemWithMode_(0);
            TheBarRuns_Milliseconds(5000);

            await UsingItemWithMode_(1);

            ItemShouldBeKept();
        }

        [TestMethod]
        public async Task SunsetTeleportReturnsTheItemWhenTheHostLookupFails()
        {
            ASunsetTeleportInTheBag();
            _mapChangeService.Setup(m => m.TryChangeMapAsync(_session, TestWorld.ShopMapId, 12, 25)).ThrowsAsync(new TimeoutException());
            await UsingItemWithMode_(0);
            TheBarRuns_Milliseconds(5000);

            await Assert.ThrowsExactlyAsync<TimeoutException>(() => UsingItemWithMode_(1));

            ItemShouldBeKept();
        }

        [TestMethod]
        public async Task SunsetTeleportShowsTheCurrentContentsOfTheSlotOnArrival()
        {
            ASunsetTeleportInTheBag();
            _mapChangeService.Setup(m => m.TryChangeMapAsync(_session, TestWorld.ShopMapId, 12, 25))
                .Callback(() => _session.Character.Hold(new ItemInstance(_item.ItemInstance.Item) { Amount = 3 }, NoscorePocketType.Etc, 42))
                .ReturnsAsync(true);
            await UsingItemWithMode_(0);
            TheBarRuns_Milliseconds(5000);

            await UsingItemWithMode_(1);

            var change = _session.LastPackets.OfType<IvnPacket>().Single().IvnSubPackets.NotNull().Single();
            Assert.AreEqual((42, (int)SunsetTeleport, 3), ((int)change.Slot, (int)change.VNum, (int)change.RareAmount));
        }

        [TestMethod]
        public async Task SunsetTeleportCannotFinishEarly()
        {
            await new Spec("Sunset Teleport is kept when the bar has not finished")
                .Given(ASunsetTeleportInTheBag)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .And(TheBarRuns_Milliseconds, 4999)
                .AndAsync(UsingItemWithMode_, (byte)1)
                .Then(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SunsetTeleportChecksEntryAgainAfterTheBar()
        {
            await new Spec("If entry is refused when the bar finishes the teleport stays in the bag")
                .Given(ASunsetTeleportInTheBag)
                .And(EntryIsRefusedAfterTheBar)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)1)
                .Then(TheSunsetBarShouldStart)
                .And(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        private void EntryIsRefusedAfterTheBar()
        {
            World.Freeze<Mock<IMapEntryService>>().SetupSequence(s => s.CanEnterAsync(_session, TestWorld.ShopMapId))
                .ReturnsAsync(true).ReturnsAsync(false);
            _handler = World.Create<ReturnItemHandler>();
        }

        [TestMethod]
        public async Task SunsetTeleportNeedsALandingSpot()
        {
            await new Spec("Without a landing spot the character keeps the teleport and no bar starts")
                .Given(ItemInInventory_, TeleportEffectValue.SunsetTeleport)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CanNotBeUsedHere)
                .And(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        private void ASunsetTeleportInTheBag()
        {
            World.MapSpots.Add(new() { MapSpotType = MapSpotType.SunsetCliff, MapId = TestWorld.ShopMapId, MapX = 12, MapY = 25, Size = 1 });
            _mapChangeService.Setup(m => m.TryChangeMapAsync(_session, TestWorld.ShopMapId, 12, 25)).ReturnsAsync(true);
            _handler = World.Create<ReturnItemHandler>();
            var item = new Item
            {
                VNum = SunsetTeleport, Type = NoscorePocketType.Etc, ItemType = ItemType.Magical,
                Effect = ItemEffectType.Teleport, EffectValue = 4
            };
            _item = _session.Character.Hold(new ItemInstance(item) { Amount = 1 }, NoscorePocketType.Etc, 42);
        }

        private void TheSunsetBarShouldStart() =>
            PacketAssert.AreEqual(new DelayPacket
            {
                Delay = 5000, Type = DelayPacketType.ItemInUse,
                Packet = new UseItemPacket
                {
                    VisualType = VisualType.Player, VisualId = _session.Character.VisualId,
                    Type = PocketType.Etc, Slot = 42, Mode = 1
                }
            }, _session.LastPackets.Single());

        private void ThePlayerShouldArriveAtTheCliff()
        {
            _mapChangeService.Verify(m => m.TryChangeMapAsync(_session, TestWorld.ShopMapId, 12, 25), Times.Once);
            PacketAssert.AreEqual(new IvnPacket
            {
                Type = PocketType.Etc, IvnSubPackets = [new IvnSubPacket { Slot = 42 }]
            }, _session.LastPackets.OfType<IvnPacket>().Single());
        }

        [TestMethod]
        public async Task WingOutsideBaseMapIsRejected()
        {
            await new Spec("Wing of Return is rejected inside an instance")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .And(CharacterIsInsideNonBaseInstance)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CanNotBeUsedHere)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingAsksWhetherToSaveThePosition()
        {
            await new Spec("Wing of Return asks whether to save the position before leaving")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SaveQuestionShouldBeAsked)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmStartsTheDelayToSaveAndLeave()
        {
            await new Spec("Confirming the save question starts the delay bar towards saving and leaving")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .Then(DelayPacketShouldReplayMode_, (byte)3)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CancelStillStartsTheDelayToLeave()
        {
            await new Spec("Cancelling the save question still starts the delay bar, towards leaving without saving")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)2)
                .Then(DelayPacketShouldReplayMode_, (byte)4)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingSavesTheSpotAndSendsToRevivalPoint()
        {
            await new Spec("After a confirmed save the wing is consumed, saves the spot and warps to the place of revival")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)3)
                .Then(ItemShouldBeConsumed)
                .And(ReturnPointShouldBeSavedAtCurrentPosition)
                .And(MapChangeShouldBeTo_, (short)1, (short)80, (short)116)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CancelledWingSendsToRevivalPointWithoutSaving()
        {
            await new Spec("After a cancelled save the wing is still consumed and warps to the place of revival, keeping the old point")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .And(AReturnPointIsSaved)
                .WhenAsync(UsingItemWithMode_, (byte)2)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)4)
                .Then(ItemShouldBeConsumed)
                .And(ReturnPointShouldNotBeSaved)
                .And(MapChangeShouldBeTo_, (short)1, (short)80, (short)116)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DesertWingOutsideTheDesertIsRefused()
        {
            await new Spec("Wing of Return (Desert) cannot be used where the place of revival is not the desert's")
                .Given(ItemInInventory_, TeleportEffectValue.DesertWingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CanNotBeUsedHere)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingInTheDesertIsRefused()
        {
            await new Spec("The desert has its own wing, so the ordinary Wing of Return cannot be used there")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .And(CharacterIsInTheDesert)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CanNotBeUsedHere)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(TeleportEffectValue.DesertWingOfReturn)]
        [DataRow(TeleportEffectValue.BugleOfReturn)]
        public async Task InTheDesertTheQuestionNamesTheDesertVillage(TeleportEffectValue effect)
        {
            await new Spec("In the desert the question says the way leads back to the desert village")
                .Given(ItemInInventory_, effect)
                .And(CharacterIsInTheDesert)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(TheQuestionShouldBe_, Game18NConstString.AmuletMessageToSavePositionAndReturnToDesertVillage)
                .ExecuteAsync();
        }

        private void TheQuestionShouldBe_(Game18NConstString expected) =>
            Assert.AreEqual(expected, _session.LastPackets.OfType<DlgiPacket>().Single().Question);

        [TestMethod]
        public async Task DesertWingInTheDesertSendsToTheDesertRevivalPoint()
        {
            await new Spec("In the desert the desert wing is consumed, saves the spot and warps to the desert place of revival")
                .Given(ItemInInventory_, TeleportEffectValue.DesertWingOfReturn)
                .And(CharacterIsInTheDesert)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)3)
                .Then(ItemShouldBeConsumed)
                .And(ReturnPointShouldBeSavedAtCurrentPosition)
                .And(MapChangeShouldBeTo_, (short)170, (short)86, (short)48)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BugleIsNotUsedUp()
        {
            await new Spec("The bugle saves the spot and warps to the place of revival but stays in the inventory")
                .Given(ItemInInventory_, TeleportEffectValue.BugleOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)3)
                .Then(ItemShouldBeKept)
                .And(ReturnPointShouldBeSavedAtCurrentPosition)
                .And(MapChangeShouldBeTo_, (short)1, (short)80, (short)116)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletWithoutReturnPointIsRejected()
        {
            await new Spec("Amulet of Return without a saved point says so and keeps the item")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.NoReturnPoint)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletWithAPointInAnotherGroupIsRefused()
        {
            await new Spec("Amulet of Return whose point lies in another region cannot be used here")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSavedInAnotherGroup)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CanNotBeUsedHere)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletMarksTheReturnPoint()
        {
            await new Spec("Amulet of Return with a saved point marks it on the map before leaving")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSaved)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(ReturnPointShouldBeMarked)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmedAmuletStartsTheDelay()
        {
            await new Spec("Clicking the marked point starts the delay bar")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSaved)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .Then(DelayPacketShouldReplayMode_, (byte)2)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletSendsBackToTheReturnPoint()
        {
            await new Spec("After the delay the Amulet of Return is consumed and warps to the saved point")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSaved)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)2)
                .Then(ItemShouldBeConsumed)
                .And(MapChangeShouldBeTo_, (short)2550, (short)20, (short)33)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletToAnAreaThatRefusesThePlayerIsKept()
        {
            await new Spec("An Amulet of Return whose point lies in an area the player may not enter says there is no way back and is kept")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSaved)
                .And(TheReturnPointRefusesThePlayer)
                .WhenAsync(UsingItemWithMode_, (byte)0)
                .Then(SayMessageShouldBe_, Game18NConstString.CantBack)
                .And(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        private void TheReturnPointRefusesThePlayer()
        {
            World.Freeze<Mock<IMapEntryService>>().Setup(s => s.RefusalFor(It.IsAny<PlayerComponentBundle>(), 2550))
                .Returns(new MsgiPacket { Message = Game18NConstString.YouMustBeChampionLevelOr });
            _handler = World.Create<ReturnItemHandler>();
        }

        [TestMethod]
        public async Task WingWithoutTheBarDoesNothing()
        {
            await new Spec("The wing's final step without the bar having been started keeps the wing and the character")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)3)
                .Then(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingBeforeTheBarEndsDoesNothing()
        {
            await new Spec("The wing's final step sent before the five-second bar has run keeps the wing")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)1)
                .And(TheBarRuns_Milliseconds, 2000)
                .AndAsync(UsingItemWithMode_, (byte)3)
                .Then(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingBarForLeavingDoesNotSave()
        {
            await new Spec("A bar started without saving cannot be completed as the saving step")
                .Given(ItemInInventory_, TeleportEffectValue.WingOfReturn)
                .WhenAsync(UsingItemWithMode_, (byte)2)
                .And(TheBarRuns_Milliseconds, 5000)
                .AndAsync(UsingItemWithMode_, (byte)3)
                .Then(ReturnPointShouldNotBeSaved)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AmuletWithoutTheBarDoesNothing()
        {
            await new Spec("The amulet's final step without the bar having been started keeps the amulet")
                .Given(ItemInInventory_, TeleportEffectValue.AmuletOfReturn)
                .And(AReturnPointIsSaved)
                .WhenAsync(UsingItemWithMode_, (byte)2)
                .Then(ItemShouldBeKept)
                .And(NoMapChange)
                .ExecuteAsync();
        }

        private void TheBarRuns_Milliseconds(int milliseconds)
        {
            World.Clock.AdvanceMilliseconds(milliseconds);
        }

        private void ItemShouldBeKept() =>
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(_item.ItemInstance.ItemVNum));

        private void ItemInInventory_(TeleportEffectValue value)
        {
            var item = new Item
            {
                VNum = ItemVNum,
                Type = NoscorePocketType.Main,
                Effect = ItemEffectType.Teleport,
                EffectValue = (short)value,
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            _item = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private void CharacterIsInsideNonBaseInstance()
        {
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.NormalInstance;
        }

        private void CharacterIsInTheDesert()
        {
            _respawnService.Setup(x => x.ResolveRespawnMapTypeId(It.IsAny<short>())).Returns(RespawnType.DefaultAct5);
            _respawnService.Setup(x => x.GetRespawnLocation(It.IsAny<PlayerComponentBundle>(), RespawnType.DefaultAct5))
                .Returns(((short)170, (short)86, (short)48));
        }

        private void AReturnPointIsSaved()
        {
            _respawnService.Setup(x => x.GetReturnPoint(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>()))
                .Returns(((short)2550, (short)20, (short)33));
        }

        private void AReturnPointIsSavedInAnotherGroup()
        {
            _respawnService.Setup(x => x.HasReturnPoint(It.IsAny<PlayerComponentBundle>())).Returns(true);
        }

        private async Task UsingItemWithMode_(byte mode)
        {
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _item, mode: mode, type: _item.Type.ToPocketType(), slot: _item.Slot));
        }

        private void NoPacketShouldBeSent() =>
            Assert.AreEqual(0, _session.LastPackets.Count);

        private void SayMessageShouldBe_(Game18NConstString expected)
        {
            var say = _session.LastPackets.OfType<SayiPacket>().FirstOrDefault();
            Assert.IsNotNull(say);
            Assert.AreEqual(expected, say.Message);
        }

        private void DelayPacketShouldReplayMode_(byte mode)
        {
            var useItem = ((UseItemPacket)_session.LastPackets.OfType<DelayPacket>().Single().Packet.NotNull()).NotNull();
            Assert.AreEqual(mode, useItem.Mode);
        }

        private void SaveQuestionShouldBeAsked()
        {
            var dialog = _session.LastPackets.OfType<DlgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AmuletMessageToSavePositionAndReturnToVillage, dialog.Question);
            Assert.AreEqual((byte)1, ((UseItemPacket)dialog.YesPacket.NotNull()).Mode);
            Assert.AreEqual((byte)2, ((UseItemPacket)dialog.NoPacket.NotNull()).Mode);
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        private void ReturnPointShouldBeMarked()
        {
            var rp = _session.LastPackets.OfType<RpPacket>().Single();
            Assert.AreEqual((2550, 20, 33), (rp.MapId, rp.X, rp.Y));
            Assert.AreEqual((byte)1, ((UseItemPacket)rp.Packet.NotNull()).Mode);
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        private void ItemShouldBeConsumed() =>
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(_item.ItemInstance.ItemVNum));

        private void ReturnPointShouldBeSavedAtCurrentPosition()
        {
            var character = _session.Character;
            _respawnService.Verify(x => x.SetReturnPoint(character, character.MapInstance.Map.MapId,
                character.PositionX, character.PositionY), Times.Once);
        }

        private void ReturnPointShouldNotBeSaved()
        {
            _respawnService.Verify(x => x.SetReturnPoint(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>(),
                It.IsAny<short>(), It.IsAny<short>()), Times.Never);
        }

        private void MapChangeShouldBeTo_(short mapId, short x, short y)
        {
            _mapChangeService.Verify(m => m.ChangeMapAsync(_session, mapId, x, y), Times.Once);
        }

        private void NoMapChange() => Assert.IsEmpty(_mapChangeService.Invocations);
    }
}
