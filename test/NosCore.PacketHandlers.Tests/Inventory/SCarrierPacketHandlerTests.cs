//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SpecialistHolderService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class SCarrierPacketHandlerTests : SpecBase
    {
        private const byte CardSlot = 0;
        private const byte HolderSlot = 1;

        private Mock<ISpecialistHolderService> _holders;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            _holders = World.Freeze<Mock<ISpecialistHolderService>>();
        }

        [TestMethod]
        public async Task AStoredCardRedrawsBothSlotsAndClosesTheWindow()
        {
            await new Spec("A stored card redraws the emptied card slot and the holder, then closes the window")
                .Given(TheCardIsStored)
                .WhenAsync(TheCardIsDroppedOnTheHolder)
                .Then(BothSlotsShouldBeRedrawn)
                .And(TheWindowClosesWith_, Game18NConstString.SpecialistInTheHolder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatCannotBeStoredIsAnswered()
        {
            await new Spec("A card the holder refuses is answered with the client's own text")
                .Given(TheCardCannotBeStored_, SpecialistStoreOutcome.CannotStore)
                .WhenAsync(TheCardIsDroppedOnTheHolder)
                .Then(ShouldReceiveMessage, Game18NConstString.NotBeAbleToPutTheSelectedSpecialistCardIntoCardHolder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnIgnoredDropSendsNothing()
        {
            await new Spec("A drop the holder ignores sends nothing")
                .Given(TheCardCannotBeStored_, SpecialistStoreOutcome.Ignored)
                .WhenAsync(TheCardIsDroppedOnTheHolder)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        private void TheCardIsStored()
        {
            var card = InventoryItemInstance.Create(ItemProvider.Create(1, 1), Session.Character.CharacterId);
            card.Type = NoscorePocketType.Equipment;
            card.Slot = CardSlot;
            var holder = InventoryItemInstance.Create(ItemProvider.Create(1, 1), Session.Character.CharacterId);
            holder.Type = NoscorePocketType.Equipment;
            holder.Slot = HolderSlot;
            SpecialistStoreResult stored = new SpecialistStored(card, null, holder);
            _holders.Setup(h => h.StoreFromEquipment(It.IsAny<PlayerComponentBundle>(), CardSlot, HolderSlot)).Returns(stored);
        }

        private void TheCardCannotBeStored_(SpecialistStoreOutcome outcome)
        {
            SpecialistStoreResult result = outcome;
            _holders.Setup(h => h.StoreFromEquipment(It.IsAny<PlayerComponentBundle>(), CardSlot, HolderSlot)).Returns(result);
        }

        private Task TheCardIsDroppedOnTheHolder() =>
            World.Create<SCarrierPacketHandler>().ExecuteAsync(new SCarrierPacket { Slot = CardSlot, HolderSlot = HolderSlot }, Session);

        private void BothSlotsShouldBeRedrawn()
        {
            var slots = Session.LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? []).OfType<IvnSubPacket>()
                .Select(i => i.Slot).ToList();
            CollectionAssert.AreEqual(new short[] { CardSlot, HolderSlot }, slots.Select(s => (short)s).ToList());
        }

        private void TheWindowClosesWith_(Game18NConstString message)
        {
            Assert.AreEqual(ShopEndPacketType.CloseSubWindow, GetLastPacket<ShopEndPacket>()?.Type);
            ShouldReceiveMessage(message);
        }
    }
}
