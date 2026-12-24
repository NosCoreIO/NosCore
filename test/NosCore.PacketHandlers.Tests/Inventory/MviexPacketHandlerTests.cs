//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class MviexPacketHandlerTests : SpecBase
    {
        private const short RaidBox = 9833;
        private const short RaidSeal = 5857;

        private MviexPacketHandler Handler;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            Handler = World.Create<MviexPacketHandler>();
        }

        [TestMethod]
        public async Task ABoxMovesToAnEmptySlot()
        {
            await new Spec("A box moves to an empty slot of the raid inventory")
                .Given(_Of_InSlot_, 1, RaidBox, 0)
                .WhenAsync(Moving_, new MviexPacket { InventoryType = PocketType.Raid, Slot = 0, Amount = 1, DestinationSlot = 10 })
                .Then(Slot_ShouldHold_Of_, 10, 1, RaidBox)
                .And(TheSlotsShouldBeSentAs_, "10, 0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PartOfAStackIsSplitOff()
        {
            await new Spec("Part of a stack moves to an empty slot")
                .Given(_Of_InSlot_, 5, RaidSeal, 0)
                .WhenAsync(Moving_, new MviexPacket { InventoryType = PocketType.Raid, Slot = 0, Amount = 2, DestinationSlot = 1 })
                .Then(Slot_ShouldHold_Of_, 0, 3, RaidSeal)
                .And(Slot_ShouldHold_Of_, 1, 2, RaidSeal)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoItemsTradePlaces()
        {
            await new Spec("Two different items trade places")
                .Given(_Of_InSlot_, 1, RaidBox, 0)
                .And(_Of_InSlot_, 5, RaidSeal, 1)
                .WhenAsync(Moving_, new MviexPacket { InventoryType = PocketType.Raid, Slot = 0, Amount = 1, DestinationSlot = 1 })
                .Then(Slot_ShouldHold_Of_, 1, 1, RaidBox)
                .And(Slot_ShouldHold_Of_, 0, 5, RaidSeal)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheRaidInventoryIsMovedIn()
        {
            await new Spec("Another pocket is refused")
                .Given(_Of_InSlot_, 1, RaidBox, 0)
                .WhenAsync(Moving_, new MviexPacket { InventoryType = PocketType.Main, Slot = 0, Amount = 1, DestinationSlot = 1 })
                .Then(TheSlotsShouldBeSentAs_, "")
                .ExecuteAsync();
        }

        private void _Of_InSlot_(int amount, short vnum, int slot) =>
            Session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Main, IsRaidItem = true }) { Amount = (short)amount },
                NoscorePocketType.Raid, (short)slot);

        private async Task Moving_(MviexPacket packet)
        {
            Session.LastPackets.Clear();
            await Handler.ExecuteAsync(packet, Session);
        }

        private void Slot_ShouldHold_Of_(int slot, int amount, short vnum)
        {
            var held = Session.Character.Inventory.LoadBySlotAndType((short)slot, NoscorePocketType.Raid);
            Assert.AreEqual((vnum, (short)amount), (held?.ItemInstance.ItemVNum, held?.ItemInstance.Amount));
        }

        private void TheSlotsShouldBeSentAs_(string expected) =>
            Assert.AreEqual(expected, string.Join(", ", Session.LastPackets.OfType<IvnPacket>().Select(p => (p.IvnSubPackets ?? []).Single().Slot)));
    }
}
