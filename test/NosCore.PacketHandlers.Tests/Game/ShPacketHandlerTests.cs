//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Packets.ClientPackets.SheepFarm;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.PacketHandlers.Game;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class ShPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ISheepFarmService> Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Service = World.Freeze<Mock<ISheepFarmService>>();
        }

        [TestMethod]
        public async Task ACatchAtASheepIsPassedOn()
        {
            await new Spec("A catch at a sheep reaches the Sheep Farm raid with the sheep's id")
                .WhenAsync(CatchingAt__, VisualType.Monster, 42L)
                .Then(TheRaidIsAskedToCatch__, VisualType.Monster, 42L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACatchAtAPlayerIsPassedOn()
        {
            await new Spec("A catch at a player reaches the Sheep Farm raid with the player's id")
                .WhenAsync(CatchingAt__, VisualType.Player, 7L)
                .Then(TheRaidIsAskedToCatch__, VisualType.Player, 7L)
                .ExecuteAsync();
        }

        private Task CatchingAt__(VisualType type, long id) =>
            World.Create<ShPacketHandler>().ExecuteAsync(new ShPacket { TargetVisualType = type, TargetId = id }, Session);

        private void TheRaidIsAskedToCatch__(VisualType type, long id) =>
            Service.Verify(s => s.CatchAsync(Session, type, id), Times.Once);
    }
}
