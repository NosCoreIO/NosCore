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
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.PacketHandlers.Game;
using NosCore.PacketHandlers.Generated;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Game
{
    // The lines a client sends in the Sheep Farm raid, read by the world's own deserializer and given to the
    // handler the world would pick for what comes out.
    [TestClass]
    public class SheepFarmClientLineTests
    {
        private readonly IDeserializer _deserializer = PacketTypes.WorldDeserializer();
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
        [DataRow("47823 #guri^514")]
        [DataRow("#guri^514")]
        [DataRow("47823 guri 514")]
        public async Task TheYesToTheQuestionSignsThePlayerUp(string line)
        {
            await ArrivesForAsync(line, World.Create<SheepFarmJoinPacketHandler>());

            Service.Verify(s => s.SignUpAsync(Session), Times.Once);
        }

        [TestMethod]
        [DataRow("47824 sh 3 2041", VisualType.Monster, 2041L)]
        [DataRow("47825 sh 1 1234", VisualType.Player, 1234L)]
        public async Task ACatchReachesTheRaidWithItsTarget(string line, VisualType type, long id)
        {
            await ArrivesForAsync(line, World.Create<ShPacketHandler>());

            Service.Verify(s => s.CatchAsync(Session, type, id), Times.Once);
        }

        [TestMethod]
        [DataRow("47823 #guri^506", GuriPacketType.EventInWaiting)]
        [DataRow("47823 guri 506", GuriPacketType.EventInWaiting)]
        public void EveryOtherGuriLineIsStillThePacketLibrarys(string line, GuriPacketType type)
        {
            var packet = _deserializer.Deserialize(line);

            Assert.AreEqual(type, ((GuriPacket)packet).Type);
            Assert.IsTrue(packet.IsValid);
        }

        [TestMethod]
        public void OnlyTheMiniGameRaidsPacketsShareAHeaderWithThePacketLibrary() =>
            CollectionAssert.AreEquivalent(new[]
            {
                typeof(SheepFarmJoinPacket), typeof(SheepFarmQuestionPacket), typeof(BushiKingJoinPacket),
                typeof(BushiKingQuestionPacket), typeof(SidedMonsterInPacket), typeof(DodgeMeteorJoinPacket),
                typeof(DodgeMeteorQuestionPacket),
            }, PacketTypes.LocalVariants());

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
