//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.PacketHandlers.Inventory;
using Moq;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class PutPacketHandlerTests
    {
        private TestWorld World;
        private IItemGenerationService Item;
        private PutPacketHandler PutPacketHandler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Item = World.GenerateItemProvider();
            Session = await World.CreateSessionAsync();
            World.UseReal<IItemDropService, ItemDropService>();
            PutPacketHandler = World.Create<PutPacketHandler>();
        }

        [TestMethod]
        public async Task DroppingPartialStackShouldKeepRemaining()
        {
            await new Spec("Dropping partial stack should keep remaining")
                .Given(CharacterHasStackOf_Items, 999)
                .WhenAsync(Dropping_Items, 500)
                .Then(InventoryShouldHaveOneItem)
                .And(ItemAmountShouldBe_, 499)
                .And(The_Of_ShouldBeRecorded, PlayerActionType.ItemDropped, 500)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingNonDroppableItemShouldFail()
        {
            await new Spec("Dropping non droppable item should fail")
                .Given(CharacterHasNonDroppableItem)
                .WhenAsync(DroppingOneItem)
                .Then(ShouldReceiveCantDropMessage)
                .And(InventoryShouldNotBeEmpty)
                .And(NothingShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingItemShouldRemoveFromInventory()
        {
            await new Spec("Dropping item should remove from inventory")
                .Given(CharacterHasDroppableItem)
                .WhenAsync(DroppingOneItem)
                .Then(InventoryShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingAtBadPositionShouldFail()
        {
            await new Spec("Dropping at bad position should fail")
                .Given(CharacterIsAtBadPosition)
                .And(CharacterHasDroppableItem)
                .WhenAsync(DroppingOneItem)
                .Then(ShouldReceiveCantDropMessage)
                .And(InventoryShouldNotBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingOutOfBoundsShouldFail()
        {
            await new Spec("Dropping out of bounds should fail")
                .Given(CharacterIsOutOfBounds)
                .And(CharacterHasDroppableItem)
                .WhenAsync(DroppingOneItem)
                .Then(ShouldReceiveCantDropMessage)
                .And(InventoryShouldNotBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemPutDownShowsNoOwner()
        {
            await new Spec("An item put down shows no owner")
                .Given(CharacterHasDroppableItem)
                .WhenAsync(DroppingOneItem)
                .Then(TheDropShouldShowOwner_, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingNothingShouldFail()
        {
            await new Spec("Dropping nothing should fail")
                .Given(CharacterHasDroppableItem)
                .WhenAsync(Dropping_, (short)0)
                .Then(NothingShouldBeDropped)
                .And(InventoryShouldNotBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingMoreThanAStackCanHoldShouldFail()
        {
            await new Spec("Dropping more than a stack can hold should fail")
                .Given(CharacterHasDroppableItem)
                .WhenAsync(Dropping_, (short)(World.WorldConfiguration.Value.MaxItemAmount + 1))
                .Then(NothingShouldBeDropped)
                .And(InventoryShouldNotBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemStaysInTheBagWhenTheBagCannotBeSaved()
        {
            await new Spec("An item is only put down once the bag is saved without it")
                .Given(CharacterHasDroppableItem)
                .And(TheCharacterCannotBeSaved)
                .WhenAsync(DroppingOneItem)
                .Then(NothingShouldBeDropped)
                .And(InventoryShouldNotBeEmpty)
                .And(ShouldReceiveCantDropMessage)
                .And(NothingShouldBeRecorded)
                .ExecuteAsync();
        }

        private void TheCharacterCannotBeSaved()
        {
            World.Freeze<Mock<ISaveService>>().Setup(s => s.SaveAsync(It.IsAny<ClientSession>(), It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
            World.UseReal<IBagTransferService, BagTransferService>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            World.UseReal<IItemDropService, ItemDropService>();
            PutPacketHandler = World.Create<PutPacketHandler>();
        }

        private async Task Dropping_(short amount) =>
            await PutPacketHandler.ExecuteAsync(new PutPacket { PocketType = PocketType.Main, Slot = 0, Amount = amount }, Session);

        private void NothingShouldBeDropped() =>
            Assert.IsFalse(Session.Character.MapInstance.LastPackets.OfType<DropPacket>().Any());

        private void TheDropShouldShowOwner_(long owner) =>
            Assert.AreEqual(owner, Session.Character.MapInstance.LastPackets.OfType<DropPacket>().Single().OwnerId);

        private void The_Of_ShouldBeRecorded(PlayerActionType type, int amount) =>
            Assert.AreEqual(1, World.RecordedActions().Count(r => r.CharacterId == Session.Character.CharacterId
                && r.Action.Type == type && r.Action.ItemVNum == 1012 && r.Action.Amount == amount && r.Action.ItemInstanceId != null));

        private void NothingShouldBeRecorded() => Assert.AreEqual(0, World.RecordedActions().Count);

        private void CharacterHasStackOf_Items(int value)
        {
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(1012, 999), 0));
        }

        private void CharacterHasDroppableItem()
        {
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(1012, 1), 0));
        }

        private void CharacterHasNonDroppableItem()
        {
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(1013, 1), 0));
        }

        private void CharacterIsAtBadPosition()
        {
            Session.Character.PositionX = 2;
            Session.Character.PositionY = 2;
        }

        private void CharacterIsOutOfBounds()
        {
            Session.Character.PositionX = -1;
            Session.Character.PositionY = -1;
        }

        private async Task Dropping_Items(int value)
        {
            await PutPacketHandler.ExecuteAsync(new PutPacket
            {
                PocketType = PocketType.Main,
                Slot = 0,
                Amount = 500
            }, Session);
        }

        private async Task DroppingOneItem()
        {
            await PutPacketHandler.ExecuteAsync(new PutPacket
            {
                PocketType = PocketType.Main,
                Slot = 0,
                Amount = 1
            }, Session);
        }

        private void InventoryShouldHaveOneItem()
        {
            Assert.AreEqual(1, Session.Character.Inventory.Count);
        }

        private void ItemAmountShouldBe_(int value)
        {
            Assert.AreEqual((short)value, Session.Character.Inventory.FirstOrDefault().Value.ItemInstance?.Amount);
        }

        private void InventoryShouldBeEmpty()
        {
            Assert.AreEqual(0, Session.Character.Inventory.Count);
        }

        private void InventoryShouldNotBeEmpty()
        {
            Assert.IsTrue(Session.Character.Inventory.Count > 0);
        }

        private void ShouldReceiveCantDropMessage()
        {
            var packet = (SayiPacket?)Session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsTrue(packet?.VisualType == VisualType.Player &&
                packet?.VisualId == Session.Character.CharacterId &&
                packet?.Type == SayColorType.Yellow &&
                packet?.Message == Game18NConstString.CantDropItem);
        }
    }
}
