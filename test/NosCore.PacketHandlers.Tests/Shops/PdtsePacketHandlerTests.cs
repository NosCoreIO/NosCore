//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class PdtsePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IProductionService> _production;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _production = World.Freeze<Mock<IProductionService>>();
        }

        private Task SendingAsync(PdtsePacketType type) =>
            World.Create<PdtsePacketHandler>().ExecuteAsync(new PdtsePacket { Type = type, VNum = 1003, EquipmentSlot = 4, UseLimitedMaterials = true, Option = PdtseOption.KeepOptions }, _session);

        [TestMethod]
        public async Task ProducingAnItemAsksTheProductionService()
        {
            await SendingAsync(PdtsePacketType.Produce);

            _production.Verify(s => s.ProduceAsync(_session, 1003, 4, true, PdtseOption.KeepOptions), Times.Once);
            _production.Verify(s => s.ShowRecipeAsync(It.IsAny<ClientSession>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        [DataRow(1, PdtseOption.KeepOptions)]
        [DataRow(2, PdtseOption.RandomOptions)]
        public async Task TheWindowDistinguishesAStationFromAChampionButton(int id, PdtseOption option)
        {
            var handler = World.Create<PdtsePacketHandler>();
            var packet = PdtsePacket.FinishCooking(2288, id);
            await handler.ExecuteAsync(packet, _session);
            _production.Verify(s => s.ProduceAsync(_session, 2288, 0, false, option), Times.Once);

            _session.Character.NpcDialog = new NpcDialog(NpcDialogWindow.Cooking, VisualType.Npc, id,
                _session.Character.MapInstanceId, OwnerVNum: 956);
            await handler.ExecuteAsync(new PdtsePacket
            {
                Type = PdtsePacketType.Produce, VNum = 2288, PocketOrMarker = PdtsePacket.CookingMarker
            }, _session);
            await handler.ExecuteAsync(new PdtsePacket { Type = PdtsePacketType.Produce, VNum = 2288 }, _session);
            await handler.ExecuteAsync(packet, _session);
            await World.Create<PdtClosePacketHandler>().ExecuteAsync(new PdtClosePacket(), _session);

            _production.Verify(s => s.CookAsync(_session, 2288, null), Times.Once);
            _production.Verify(s => s.CookAsync(_session, 2288, id), Times.Once);
            _production.Verify(s => s.CloseCooking(_session), Times.Once);
            _production.VerifyNoOtherCalls();
        }

        [TestMethod]
        [DataRow(3L)]
        [DataRow(255L)]
        [DataRow(4_000_000_001L)]
        public async Task AStationIdIsNotAnEquipmentButton(long id)
        {
            _session.Character.NpcDialog = new NpcDialog(NpcDialogWindow.Shop, VisualType.Npc, 10,
                _session.Character.MapInstanceId);
            var packet = PdtsePacket.FinishCooking(1003, id);
            Assert.IsTrue(packet.IsValid);

            await World.Create<PdtsePacketHandler>().ExecuteAsync(packet, _session);

            _production.VerifyNoOtherCalls();
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(0)]
        public async Task EquipmentStillAcceptsAnAbsentButton(int option)
        {
            var packet = new PdtsePacket
            {
                Type = PdtsePacketType.Produce, VNum = 1003, PocketOrMarker = 0, Slot = 0,
                OptionOrStationId = option, UseLimitedMaterials = false
            };

            await World.Create<PdtsePacketHandler>().ExecuteAsync(packet, _session);

            _production.Verify(s => s.ProduceAsync(_session, 1003, 0, false, PdtseOption.None), Times.Once);
            _production.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ChoosingAnItemShowsItsRecipe()
        {
            await SendingAsync(PdtsePacketType.ShowRecipe);

            _production.Verify(s => s.ShowRecipeAsync(_session, 1003), Times.Once);
            _production.Verify(s => s.ProduceAsync(It.IsAny<ClientSession>(), It.IsAny<short>(), It.IsAny<short?>(), It.IsAny<bool?>(), It.IsAny<PdtseOption>()), Times.Never);
        }

        [TestMethod]
        public async Task AnUnknownTypeDoesNothing()
        {
            await SendingAsync((PdtsePacketType)99);

            _production.VerifyNoOtherCalls();
        }
    }
}
