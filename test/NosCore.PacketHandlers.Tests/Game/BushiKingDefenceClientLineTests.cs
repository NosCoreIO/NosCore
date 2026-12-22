//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BushiKingDefenceService;
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.PacketHandlers.Game;
using NosCore.PacketHandlers.Generated;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Game
{
    // The lines a client sends in the Bushi King Defence raid, read by the world's own deserializer and given
    // to the handler the world would pick for what comes out. The ids are made up.
    [TestClass]
    public class BushiKingDefenceClientLineTests
    {
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();
        private TestWorld World;
        private ClientSession Session;
        private Mock<IBushiKingDefenceService> Service;
        private Mock<ISheepFarmService> SheepFarm;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Service = World.Freeze<Mock<IBushiKingDefenceService>>();
            SheepFarm = World.Freeze<Mock<ISheepFarmService>>();
        }

        [TestMethod]
        [DataRow("47823 #guri^518")]
        [DataRow("#guri^518")]
        [DataRow("47823 guri 518")]
        public async Task TheYesToTheQuestionSignsThePlayerUp(string line)
        {
            await ArrivesForAsync(line, World.Create<BushiKingJoinPacketHandler>());

            Service.Verify(s => s.SignUpAsync(Session), Times.Once);
        }

        [TestMethod]
        public async Task TheYesToTheSheepFarmsQuestionIsStillTheSheepFarms()
        {
            await ArrivesForAsync("47823 #guri^514", World.Create<SheepFarmJoinPacketHandler>());

            SheepFarm.Verify(s => s.SignUpAsync(Session), Times.Once);
            Service.Verify(s => s.SignUpAsync(It.IsAny<ClientSession>()), Times.Never);
        }

        [TestMethod]
        [DataRow("47824 toria 3 2043", VisualType.Monster, 2043L)]
        [DataRow("47825 toria 1 1234", VisualType.Player, 1234L)]
        public async Task TheAttackButtonReachesTheRaidWithItsTarget(string line, VisualType type, long id)
        {
            await ArrivesForAsync(line, World.Create<ToriaPacketHandler>());

            Service.Verify(s => s.StrikeAsync(Session, type, id), Times.Once);
        }

        [TestMethod]
        [DataRow("47826 toris 1 1234", VisualType.Player, 1234L)]
        [DataRow("47827 toris 3 2043", VisualType.Monster, 2043L)]
        public async Task TheSkillButtonReachesTheRaidWithItsTarget(string line, VisualType type, long id)
        {
            await ArrivesForAsync(line, World.Create<TorisPacketHandler>());

            Service.Verify(s => s.UseSkillAsync(Session, type, id), Times.Once);
        }

        [TestMethod]
        public async Task TheSkillButtonWithNothingSelectedDoesNothing()
        {
            await ArrivesForAsync("47828 toris 1520", World.Create<TorisPacketHandler>());

            Service.Verify(s => s.UseSkillAsync(It.IsAny<ClientSession>(), It.IsAny<VisualType>(), It.IsAny<long>()), Times.Never);
        }

        private async Task ArrivesForAsync(string line, IPacketHandler handler)
        {
            var packet = _deserializer.Deserialize(line);

            Assert.AreEqual(handler.PacketType, packet.GetType(), "handlers are looked up by the exact type the deserializer produces");
            Assert.IsTrue(packet.IsValid, string.Join("; ", packet.ValidationResult.Select(result => result.ErrorMessage)));
            Assert.IsTrue(GeneratedPacketHandlers.WorldHandlerTypes.Contains(handler.GetType()), "the world registers the handler");
            await handler.ExecuteAsync(packet, Session);
        }
    }
}
