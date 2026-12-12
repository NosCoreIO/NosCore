//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.PacketHandlers.Warehouse;
using NosCore.Packets.ClientPackets.Warehouse;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Warehouse
{
    // The rules are tested on PersonalWarehouseService; these check which warehouse each packet names.
    [TestClass]
    public class PersonalWarehouseHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IPersonalWarehouseService> Warehouse;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Warehouse = World.Freeze<Mock<IPersonalWarehouseService>>();
        }

        [TestMethod]
        [DataRow(false, WarehouseType.Warehouse)]
        [DataRow(true, WarehouseType.PetWarehouse)]
        public async Task ADepositGoesToTheWarehouseItNames(bool partnerBackpack, WarehouseType expected)
        {
            await World.Create<DepositPacketHandler>().ExecuteAsync(new DepositPacket
            {
                Inventory = PocketType.Equipment, Slot = 3, Amount = 7, NewSlot = 12, PartnerBackpack = partnerBackpack
            }, Session);

            Warehouse.Verify(s => s.DepositAsync(Session, expected, PocketType.Equipment, 3, 7, 12), Times.Once);
        }

        [TestMethod]
        [DataRow(false, WarehouseType.Warehouse)]
        [DataRow(true, WarehouseType.PetWarehouse)]
        public async Task AWithdrawalComesFromTheWarehouseItNames(bool petBackpack, WarehouseType expected)
        {
            await World.Create<WithdrawPacketHandler>().ExecuteAsync(new WithdrawPacket
            {
                Slot = 4, Amount = 2, PetBackpack = petBackpack
            }, Session);

            Warehouse.Verify(s => s.WithdrawAsync(Session, expected, 4, 2), Times.Once);
        }

        [TestMethod]
        [DataRow(false, WarehouseType.Warehouse)]
        [DataRow(true, WarehouseType.PetWarehouse)]
        public async Task AMoveStaysInTheWarehouseItNames(bool partnerBackpack, WarehouseType expected)
        {
            await World.Create<ReposPacketHandler>().ExecuteAsync(new ReposPacket
            {
                OldSlot = 3, Amount = 5, NewSlot = 4, PartnerBackpack = partnerBackpack
            }, Session);

            Warehouse.Verify(s => s.MoveAsync(Session, expected, 3, 5, 4), Times.Once);
        }
    }
}
