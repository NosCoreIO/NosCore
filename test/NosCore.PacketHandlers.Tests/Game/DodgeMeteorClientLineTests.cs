//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BushiKingDefenceService;
using NosCore.GameObject.Services.DodgeMeteorService;
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.PacketHandlers.Game;
using NosCore.PacketHandlers.Generated;
using NosCore.Packets.Interfaces;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Game
{
    // The lines a client sends for the Dodge Meteor raid, read by the world's own deserializer and given to
    // the handler the world would pick for what comes out. The ids are made up.
    [TestClass]
    public class DodgeMeteorClientLineTests
    {
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();
        private TestWorld World;
        private ClientSession Session;
        private Mock<IDodgeMeteorService> Service;
        private Mock<ISheepFarmService> SheepFarm;
        private Mock<IBushiKingDefenceService> BushiKing;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Service = World.Freeze<Mock<IDodgeMeteorService>>();
            SheepFarm = World.Freeze<Mock<ISheepFarmService>>();
            BushiKing = World.Freeze<Mock<IBushiKingDefenceService>>();
        }

        [TestMethod]
        [DataRow("47823 #guri^516")]
        [DataRow("#guri^516")]
        [DataRow("47823 guri 516")]
        public async Task TheYesToTheQuestionSignsThePlayerUp(string line)
        {
            await ArrivesForAsync(line, World.Create<DodgeMeteorJoinPacketHandler>());

            Service.Verify(s => s.SignUpAsync(Session), Times.Once);
        }

        [TestMethod]
        public async Task TheYesToTheOtherRaidsQuestionsIsStillTheirs()
        {
            await ArrivesForAsync("47823 #guri^514", World.Create<SheepFarmJoinPacketHandler>());
            await ArrivesForAsync("47824 #guri^518", World.Create<BushiKingJoinPacketHandler>());

            SheepFarm.Verify(s => s.SignUpAsync(Session), Times.Once);
            BushiKing.Verify(s => s.SignUpAsync(Session), Times.Once);
            Service.Verify(s => s.SignUpAsync(It.IsAny<ClientSession>()), Times.Never);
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
