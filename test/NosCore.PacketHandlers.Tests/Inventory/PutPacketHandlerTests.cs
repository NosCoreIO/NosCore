//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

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
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlacedMinilandObjectCannotBeDropped()
        {
            await new Spec("An object standing in the miniland cannot be dropped")
                .Given(CharacterHasDroppableItem)
                .And(TheItemIsPlacedInTheMiniland)
                .WhenAsync(DroppingOneItem)
                .Then(ShouldReceiveCantDropMessage)
                .And(InventoryShouldNotBeEmpty)
                .ExecuteAsync();
        }

        private void TheItemIsPlacedInTheMiniland()
        {
            var owner = Session.Character.CharacterId;
            var miniland = World.Freeze<Mock<IMinilandService>>();
            miniland.Setup(m => m.IsPlaced(owner, It.IsAny<System.Guid>())).Returns(true);
            PutPacketHandler = World.Create<PutPacketHandler>();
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
        public async Task DroppingWhileAPrivateShopIsOpenShouldFail()
        {
            await new Spec("Dropping while a private shop is open should fail")
                .Given(CharacterHasDroppableItem)
                .And(CharacterHasAPrivateShopOpen)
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

        private async Task Dropping_(short amount) =>
            await PutPacketHandler.ExecuteAsync(new PutPacket { PocketType = PocketType.Main, Slot = 0, Amount = amount }, Session);

        private void NothingShouldBeDropped() =>
            Assert.IsFalse(Session.Character.MapInstance.LastPackets.OfType<DropPacket>().Any());

        private void TheDropShouldShowOwner_(long owner) =>
            Assert.AreEqual(owner, Session.Character.MapInstance.LastPackets.OfType<DropPacket>().Single().OwnerId);

        private void CharacterHasAPrivateShopOpen() =>
            Session.Character.Shop = new NosCore.GameObject.Services.ShopService.Shop();

        private void CharacterHasStackOf_Items(int value)
        {
            Session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(Item.Create(1012, 999), 0));
        }

        private void CharacterHasDroppableItem()
        {
            Session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(Item.Create(1012, 1), 0));
        }

        private void CharacterHasNonDroppableItem()
        {
            Session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(Item.Create(1013, 1), 0));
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
            Assert.AreEqual(1, Session.Character.InventoryService.Count);
        }

        private void ItemAmountShouldBe_(int value)
        {
            Assert.AreEqual((short)value, Session.Character.InventoryService.FirstOrDefault().Value.ItemInstance?.Amount);
        }

        private void InventoryShouldBeEmpty()
        {
            Assert.AreEqual(0, Session.Character.InventoryService.Count);
        }

        private void InventoryShouldNotBeEmpty()
        {
            Assert.IsTrue(Session.Character.InventoryService.Count > 0);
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
