//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Warehouse;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.ClientPackets.Warehouse;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Warehouse
{
    [TestClass]
    public class FamilyWarehousePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IFamilyWarehouseService> Warehouse;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Warehouse = World.Freeze<Mock<IFamilyWarehouseService>>();
        }

        [TestMethod]
        public async Task ADepositIsPassedOnWithItsPocketSlotsAndAmount()
        {
            await World.Create<FDepositPacketHandler>().ExecuteAsync(
                new FDepositPacket { Inventory = PocketType.Main, Slot = 1, Amount = 4, NewSlot = 2 }, Session);

            Warehouse.Verify(w => w.DepositAsync(Session, PocketType.Main, 1, 4, 2), Times.Once);
        }

        [TestMethod]
        public async Task AWithdrawalIsPassedOnWithItsSlotAndAmount()
        {
            await World.Create<FWithdrawPacketHandler>().ExecuteAsync(new FWithdrawPacket { Slot = 3, Amount = 5 }, Session);

            Warehouse.Verify(w => w.WithdrawAsync(Session, 3, 5), Times.Once);
        }

        [TestMethod]
        public async Task AMoveIsPassedOnWithBothSlotsAndTheAmount()
        {
            await World.Create<FReposPacketHandler>().ExecuteAsync(new FReposPacket { OldSlot = 3, Amount = 2, NewSlot = 6 }, Session);

            Warehouse.Verify(w => w.MoveAsync(Session, 3, 2, 6), Times.Once);
        }

        [TestMethod]
        public async Task TheHistoryRequestOpensTheHistory()
        {
            await World.Create<FslogCtsPacketHandler>().ExecuteAsync(new FslogCtsPacket(), Session);

            Warehouse.Verify(w => w.OpenHistoryAsync(Session), Times.Once);
        }
    }
}
