//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MoritiusShipService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;
using ShipService = NosCore.GameObject.Services.MoritiusShipService.MoritiusShipService;

namespace NosCore.GameObject.Tests.Services.MoritiusShipService
{
    [TestClass]
    public class MoritiusShipServiceTests
    {
        private TestWorld World;
        private ShipService _service;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;
        private Mock<IMapChangeService> _mapChange;
        private readonly List<ScriptedInstanceRun> _runs = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition { Deck = new DeckArea(6, 22, 1, 1) });
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadScriptAsync(It.IsAny<string>())).ReturnsAsync(script.Object);
            _scriptedInstances.Setup(s => s.InstantiateAsync(script.Object, MapInstanceType.NormalInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript loaded, MapInstanceType _, IInstanceRunHost host) => NewRun(loaded, host));
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>()))
                .Returns((Guid room) => _runs.FirstOrDefault(r => r.Rooms.Values.Contains(room)));
            var maps = World.Freeze<Mock<IMapInstanceAccessorService>>();
            maps.Setup(s => s.GetMapInstance(It.IsAny<Guid>())).Returns((Guid room) =>
                _runs.SelectMany(r => r.Rooms.Values).Contains(room) ? World.GetBaseMap(0) : null);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<ShipService>();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
        }

        private ScriptedInstanceRun NewRun(IInstanceScript script, IInstanceRunHost host)
        {
            var room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map { MapId = 2650, NameI18NKey = "ship", Data = [1, 0, 1, 0, 0] },
                Guid.NewGuid(), false, MapInstanceType.NormalInstance);
            var run = World.CreateInstanceRun(host, script, new Dictionary<int, MapInstance> { [0] = room });
            _runs.Add(run);
            return run;
        }

        [TestMethod]
        [DataRow(MoritiusShip.Mukrash, ShipService.MukrashScript, 60L)]
        [DataRow(MoritiusShip.SaintMaria, ShipService.SaintMariaScript, 90L)]
        public async Task EachShipRunsItsOwnScriptAndTellsHowLongTheCrossingTakes(MoritiusShip ship, string script, long seconds)
        {
            await _service.BoardAsync(_session, ship);

            _scriptedInstances.Verify(s => s.LoadScriptAsync(script), Times.Once);
            Assert.AreEqual(script, _runs.Single().Host.Name);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, _runs.Single().Rooms.Values.Single(), 6, 22), Times.Once);
            var told = _session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.TransportToMoritiusShortly, told.Message);
            Assert.AreEqual(seconds, told.Game18NArguments.Single());
        }

        [TestMethod]
        public async Task EveryPassengerHasTheirOwnCrossing()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = World.GetBaseMap(0);

            await _service.BoardAsync(_session, MoritiusShip.Mukrash);
            await _service.BoardAsync(other, MoritiusShip.Mukrash);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task BoardingAgainStartsANewCrossing()
        {
            await _service.BoardAsync(_session, MoritiusShip.SaintMaria);
            await _service.BoardAsync(_session, MoritiusShip.SaintMaria);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task TheCrossingStartsOnceAboardAndLandsWhenItsScriptEnds()
        {
            await _service.BoardAsync(_session, MoritiusShip.Mukrash);
            World.Clock.Advance(Duration.FromSeconds(15));

            Assert.AreEqual(TimeSpan.Zero, _runs.Single().Host.AlreadyElapsed);
            Assert.AreEqual(TimeSpan.Zero, _runs.Single().Host.ReturnDelay);
        }

        [TestMethod]
        public async Task TheDeadStayAshore()
        {
            _session.Character.IsAlive = false;

            await _service.BoardAsync(_session, MoritiusShip.Mukrash);

            Assert.AreEqual(0, _runs.Count);
        }

        [TestMethod]
        public async Task APlayerMoritiusRefusesStaysAshore()
        {
            World.Freeze<Mock<IMapEntryService>>()
                .Setup(s => s.CanEnterAsync(_session, World.Spot(MapSpotType.MoritiusShipLanding).MapId)).ReturnsAsync(false);

            await World.Create<ShipService>().BoardAsync(_session, MoritiusShip.Mukrash);

            Assert.AreEqual(0, _runs.Count);
        }

        [TestMethod]
        public async Task NobodyIsToldACrossingBeganWhenTheScriptIsMissing()
        {
            _scriptedInstances.Setup(s => s.LoadScriptAsync(It.IsAny<string>())).ReturnsAsync((IInstanceScript?)null);

            await _service.BoardAsync(_session, MoritiusShip.Mukrash);

            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task ThePassengerLandsAtMoritiusOnceTheShipArrives()
        {
            await _service.BoardAsync(_session, MoritiusShip.SaintMaria);
            var host = _runs.Single().Host;

            await host.EndedAsync(_runs.Single(), EndStateType.Success);
            await host.ReturnAsync(_session);

            var landing = World.Spot(MapSpotType.MoritiusShipLanding);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, landing.MapId, landing.MapX, landing.MapY), Times.Once);
        }

        [TestMethod]
        public async Task AnUnfinishedCrossingSendsThePassengerBack()
        {
            await _service.BoardAsync(_session, MoritiusShip.Mukrash);
            var (mapId, mapX, mapY) = (_session.Character.MapId, _session.Character.MapX, _session.Character.MapY);

            await _runs.Single().Host.ReturnAsync(_session);

            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, mapX, mapY), Times.Once);
        }
    }
}
