//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class SellPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<INpcSellService> NpcSellService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            NpcSellService = World.Freeze<Mock<INpcSellService>>();
        }

        [TestMethod]
        public async Task SellIsHandedToTheNpcSellService()
        {
            await new Spec("A sell packet hands its pocket, slot and amount to the NPC sell service")
                .WhenAsync(SellingTwoFromTheEquipmentPocket)
                .Then(TheNpcSellServiceShouldSellThem)
                .ExecuteAsync();
        }

        private Task SellingTwoFromTheEquipmentPocket() =>
            World.Create<SellPacketHandler>().ExecuteAsync(
                new SellPacket { Slot = 3, Amount = 2, Data = (short)NoscorePocketType.Equipment }, Session);

        private void TheNpcSellServiceShouldSellThem() =>
            NpcSellService.Verify(s => s.SellAsync(Session, NoscorePocketType.Equipment, 3, 2), Times.Once);
    }
}
