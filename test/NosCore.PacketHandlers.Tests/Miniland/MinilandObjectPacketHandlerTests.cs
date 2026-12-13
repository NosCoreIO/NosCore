//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.PacketHandlers.Miniland;
using NosCore.PacketHandlers.Miniland.MinilandObjects;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Miniland
{
    // The rules are tested on MinilandObjectService, MinilandService and MinigameService; these check what each packet asks of them.
    [TestClass]
    public class MinilandObjectPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IMinilandObjectService> Objects;
        private Mock<IMinilandService> Minilands;
        private Mock<IMinigameService> Minigames;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Objects = World.Freeze<Mock<IMinilandObjectService>>();
            Minilands = World.Freeze<Mock<IMinilandService>>();
            Minigames = World.Freeze<Mock<IMinigameService>>();
        }

        [TestMethod]
        public async Task PlacingAnObjectNamesItsSlotAndPosition()
        {
            await World.Create<AddobjPacketHandler>().ExecuteAsync(new AddobjPacket { Slot = 3, PositionX = 10, PositionY = 12 }, Session);

            Objects.Verify(s => s.AddAsync(Session, 3, 10, 12), Times.Once);
        }

        [TestMethod]
        public async Task RemovingAnObjectNamesItsSlot()
        {
            await World.Create<RmvobjPacketHandler>().ExecuteAsync(new RmvobjPacket { Slot = 3 }, Session);

            Objects.Verify(s => s.RemoveAsync(Session, 3), Times.Once);
        }

        [TestMethod]
        public async Task UsingAnObjectNamesItsSlot()
        {
            await World.Create<UseobjPacketHandler>().ExecuteAsync(new UseObjPacket("Owner") { Slot = 3 }, Session);

            Objects.Verify(s => s.UseAsync(Session, 3), Times.Once);
        }

        [TestMethod]
        public async Task AnEditIsHandedOverAsSent()
        {
            var packet = new MLEditPacket { Type = MinilandEditType.Intro, Value = "Welcome" };

            await World.Create<MlEditPacketHandler>().ExecuteAsync(packet, Session);

            Minilands.Verify(s => s.EditAsync(Session, packet), Times.Once);
        }

        [TestMethod]
        public async Task AMinigameAnswerIsHandedOverAsSent()
        {
            var packet = new MinigamePacket { Type = MinigamePacketType.Play, Id = 0 };

            await World.Create<MgPacketHandler>().ExecuteAsync(packet, Session);

            Minigames.Verify(s => s.AnswerAsync(Session, packet), Times.Once);
        }
    }
}
