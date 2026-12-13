//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MinilandService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class BiPacketHandlerTests : SpecBase
    {
        private BiPacketHandler BiPacketHandler;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            BiPacketHandler = World.Create<BiPacketHandler>();
        }

        [TestMethod]
        public async Task DeletingItemFromMainSlotShouldClearSlot()
        {
            await new Spec("Deleting item from main slot should clear slot")
                .Given(AnItemWith999QuantityInSlot0)
                .WhenAsync(ConfirmingDeletionFromMainSlot_, 0)
                .Then(SlotShouldBeCleared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingItemFromEquipmentSlotShouldClearInventory()
        {
            await new Spec("Deleting item from equipment slot should clear inventory")
                .Given(AnEquipmentItemInSlot_, 0)
                .WhenAsync(ConfirmingDeletionFromEquipmentSlot)
                .Then(InventoryShouldBeEmpty)
                .And(SlotShouldBeCleared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlacedMinilandObjectIsNotDestroyed()
        {
            await new Spec("An object standing in the miniland is not destroyed from the bag")
                .Given(AnItemWith999QuantityInSlot0)
                .And(TheItemIsPlacedInTheMiniland)
                .WhenAsync(ConfirmingDeletionFromMainSlot_, 0)
                .Then(TheItemIsStillThere)
                .ExecuteAsync();
        }

        private void TheItemIsPlacedInTheMiniland()
        {
            var owner = Session.Character.CharacterId;
            var miniland = World.Freeze<Mock<IMinilandService>>();
            miniland.Setup(m => m.IsPlaced(owner, It.IsAny<System.Guid>())).Returns(true);
            BiPacketHandler = World.Create<BiPacketHandler>();
        }

        [TestMethod]
        public async Task DroppingAnItemOnTheBinAsksWhetherToDestroyIt()
        {
            await new Spec("Dropping an item on the bin asks whether to destroy it")
                .Given(AnItemWith999QuantityInSlot0)
                .WhenAsync(SendingTheBinRequestWith_, (RequestDeletionType?)null)
                .Then(TheQuestion_IsAskedWithYesLeadingTo_, Game18NConstString.ItemWillDestroy, RequestDeletionType.Requested)
                .And(TheItemIsStillThere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AgreeingOnceAsksForConfirmation()
        {
            await new Spec("Agreeing to destroy an item asks a second time before destroying it")
                .Given(AnItemWith999QuantityInSlot0)
                .WhenAsync(SendingTheBinRequestWith_, (RequestDeletionType?)RequestDeletionType.Requested)
                .Then(TheQuestion_IsAskedWithYesLeadingTo_, Game18NConstString.AskDestroyItem, RequestDeletionType.Confirmed)
                .And(TheItemIsStillThere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DecliningKeepsTheItem()
        {
            await new Spec("Declining the destruction keeps the item and sends nothing")
                .Given(AnItemWith999QuantityInSlot0)
                .WhenAsync(SendingTheBinRequestWith_, (RequestDeletionType?)RequestDeletionType.Declined)
                .Then(NothingIsSent)
                .And(TheItemIsStillThere)
                .ExecuteAsync();
        }

        private async Task SendingTheBinRequestWith_(RequestDeletionType? option)
        {
            await BiPacketHandler.ExecuteAsync(new BiPacket
            {
                Option = option,
                Slot = 0,
                PocketType = PocketType.Main
            }, Session);
        }

        private void TheQuestion_IsAskedWithYesLeadingTo_(Game18NConstString question, RequestDeletionType yes)
        {
            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new BiPacket { PocketType = PocketType.Main, Slot = 0, Option = yes },
                NoPacket = new BiPacket { PocketType = PocketType.Main, Slot = 0, Option = RequestDeletionType.Declined },
                Question = question,
            }, Session.LastPackets.OfType<DlgiPacket>().Single());
        }

        private void TheItemIsStillThere()
        {
            Assert.AreEqual(999, Session.Character.InventoryService.Values.Single().ItemInstance.Amount);
        }

        private void NothingIsSent() => Assert.AreEqual(0, Session.LastPackets.Count);

        private void AnItemWith999QuantityInSlot0()
        {
            CharacterHasItem(1012, 999);
        }

        private async Task ConfirmingDeletionFromMainSlot_(int value)
        {
            await BiPacketHandler.ExecuteAsync(new BiPacket
            {
                Option = RequestDeletionType.Confirmed,
                Slot = (byte)value,
                PocketType = PocketType.Main
            }, Session);
        }

        private void SlotShouldBeCleared()
        {
            var packet = GetLastPacket<IvnPacket>();
            Assert.IsNotNull(packet);
            Assert.IsTrue(packet.IvnSubPackets?.All(iv => iv.Slot == 0 && iv.VNum == 0) ?? false);
        }

        private void AnEquipmentItemInSlot_(int value)
        {
            CharacterHasItem(1);
        }

        private async Task ConfirmingDeletionFromEquipmentSlot()
        {
            await BiPacketHandler.ExecuteAsync(new BiPacket
            {
                Option = RequestDeletionType.Confirmed,
                Slot = 0,
                PocketType = PocketType.Equipment
            }, Session);
        }

    }
}
