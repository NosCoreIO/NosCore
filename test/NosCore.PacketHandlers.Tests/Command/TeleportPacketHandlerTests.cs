//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class TeleportPacketHandlerTests
    {
        private TestWorld World;
        private TeleportPacketHandler Handler;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IMapChangeService> MapChangeService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            MapChangeService = World.Freeze<Mock<IMapChangeService>>();

            Handler = World.Create<TeleportPacketHandler>();
        }

        [TestMethod]
        public async Task TeleportingToPlayerShouldChangeMapInstance()
        {
            await new Spec("Teleporting to player should change map instance")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnline)
                .WhenAsync(TeleportingToPlayer)
                .Then(MapChangeServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeleportingToMapByIdShouldChangeMap()
        {
            await new Spec("Teleporting to map by id should change map")
                .Given(CharacterIsOnMap)
                .WhenAsync(TeleportingToMapById)
                .Then(MapChangeByIdShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeleportingToUnknownPlayerTellsTheCallerTheyAreNotLoggedIn()
        {
            await new Spec("Teleporting to unknown player tells the caller the player is not logged in")
                .Given(CharacterIsOnMap)
                .WhenAsync(TeleportingToUnknownPlayer)
                .Then(NoMapChangeShouldOccur)
                .And(CallerIsToldThePlayerIsNotLoggedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeleportingToPlayerLandsWhereTheTargetStands()
        {
            await new Spec("Teleport-to-player lands on the target's current cell, not its saved base-map position or the caller's")
                .Given(CharacterIsOnMap)
                .And(TargetStandsAt_WithSavedPosition_, (short)77, (short)88, (short)20, (short)33)
                .And(CallerIsAtDifferentPosition_, (short)10, (short)10)
                .WhenAsync(TeleportingToPlayer)
                .Then(MapChangeInstanceCalledWithCoords_, 77, 88)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeleportingToMapByIdForwardsPacketMapXYCoordinates()
        {
            await new Spec("Teleport-by-map-id forwards the packet's MapX/MapY to ChangeMapAsync")
                .Given(CharacterIsOnMap)
                .WhenAsync(TeleportingToMapByIdAt_, (short)5, (short)5)
                .Then(MapChangeByIdCalledWithMapAndCoords_, (short)1, (short)5, (short)5)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("1", (short)5000, (short)5000, "(5000,5000)")]
        [DataRow("9999", (short)1, (short)1, "9999")]
        public async Task APlaceThatDoesNotExistIsNotFound(string map, short x, short y, string named)
        {
            CharacterIsOnMap();

            await Handler.ExecuteAsync(new TeleportPacket { TeleportArgument = map, MapX = x, MapY = y }, Session);

            NoMapChangeShouldOccur();
            var answer = Session.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.CanNotFind, answer.Message);
            Assert.AreEqual(named, answer.Game18NArguments.Single()?.ToString());
        }

        private void TargetStandsAt_WithSavedPosition_(short x, short y, short savedX, short savedY)
        {
            TargetSession.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.PositionX = x;
            TargetSession.Character.PositionY = y;
            TargetSession.Character.EnteredFrom = new HomeCell(TestWorld.TestMapId, savedX, savedY);
        }

        private void CallerIsAtDifferentPosition_(short x, short y)
        {
            Session.Character.PositionX = x;
            Session.Character.PositionY = y;
        }

        private async Task TeleportingToMapByIdAt_(short x, short y)
        {
            await Handler.ExecuteAsync(new TeleportPacket
            {
                TeleportArgument = "1",
                MapX = x,
                MapY = y,
            }, Session);
        }

        private void MapChangeInstanceCalledWithCoords_(int expectedX, int expectedY)
        {
            MapChangeService.Verify(x => x.ChangeMapInstanceAsync(
                Session,
                It.IsAny<System.Guid>(),
                It.Is<int?>(v => v == expectedX),
                It.Is<int?>(v => v == expectedY)), Times.Once);
        }

        private void MapChangeByIdCalledWithMapAndCoords_(short expectedMapId, short expectedX, short expectedY)
        {
            MapChangeService.Verify(x => x.ChangeMapAsync(
                Session,
                It.Is<short?>(v => v == expectedMapId),
                It.Is<short?>(v => v == expectedX),
                It.Is<short?>(v => v == expectedY)), Times.Once);
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void TargetIsOnline()
        {
            TargetSession.Character.MapInstance = World.GetBaseMap(1);
        }

        private async Task TeleportingToPlayer()
        {
            await Handler.ExecuteAsync(new TeleportPacket
            {
                TeleportArgument = TargetSession.Character.Name
            }, Session);
        }

        private async Task TeleportingToMapById()
        {
            await Handler.ExecuteAsync(new TeleportPacket
            {
                TeleportArgument = "1",
                MapX = 5,
                MapY = 5
            }, Session);
        }

        private async Task TeleportingToUnknownPlayer()
        {
            await Handler.ExecuteAsync(new TeleportPacket
            {
                TeleportArgument = "UnknownPlayerName123"
            }, Session);
        }

        private void MapChangeServiceShouldBeCalled()
        {
            MapChangeService.Verify(x => x.ChangeMapInstanceAsync(
                It.IsAny<ClientSession>(),
                It.IsAny<System.Guid>(),
                It.IsAny<int?>(),
                It.IsAny<int?>()), Times.Once);
        }

        private void MapChangeByIdShouldBeCalled()
        {
            MapChangeService.Verify(x => x.ChangeMapAsync(
                It.IsAny<ClientSession>(),
                It.IsAny<short?>(),
                It.IsAny<short?>(),
                It.IsAny<short?>()), Times.Once);
        }

        private void CallerIsToldThePlayerIsNotLoggedIn()
        {
            Assert.AreEqual(Game18NConstString.PlayerIsNotLoggedIn, Session.LastPackets.OfType<InfoiPacket>().Single().Message);
        }

        private void NoMapChangeShouldOccur()
        {
            MapChangeService.Verify(x => x.ChangeMapInstanceAsync(
                It.IsAny<ClientSession>(),
                It.IsAny<System.Guid>(),
                It.IsAny<int?>(),
                It.IsAny<int?>()), Times.Never);
            MapChangeService.Verify(x => x.ChangeMapAsync(
                It.IsAny<ClientSession>(),
                It.IsAny<short?>(),
                It.IsAny<short?>(),
                It.IsAny<short?>()), Times.Never);
        }
    }
}
