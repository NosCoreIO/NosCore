//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class WearPcPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IPartnerEquipmentService> Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Service = World.Freeze<Mock<IPartnerEquipmentService>>();
        }

        [TestMethod]
        public async Task APartnerCardFromTheCardInventoryIsWornByThePartnerShown()
        {
            await new Spec("A partner specialist card double-clicked in the card inventory is put on the partner shown")
                .WhenAsync(DoubleClickingTheCardInSlot_WithPartner_Shown, 3, 2)
                .Then(ThePartnerWearsTheCardInSlot_OfPartner_, 3, 2)
                .ExecuteAsync();
        }

        private Task DoubleClickingTheCardInSlot_WithPartner_Shown(int slot, int partner) =>
            World.Create<WearPcPacketHandler>().ExecuteAsync(
                new WearPcPacket { InventorySlot = (byte)slot, PartnerSlot = (byte)partner }, Session);

        private void ThePartnerWearsTheCardInSlot_OfPartner_(int slot, int partner) =>
            Service.Verify(s => s.WearAsync(It.IsAny<PlayerComponentBundle>(), NoscorePocketType.Specialist, (short)slot, (byte)partner), Times.Once);
    }
}
