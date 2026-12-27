//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Act5Ship = NosCore.GameObject.Services.Act5ShipService.Act5ShipService;

namespace NosCore.GameObject.Tests.Services.Act5ShipService
{
    [TestClass]
    public class Act5ShipSailingTests
    {
        private static readonly Instant Sailing = Instant.FromUtc(2026, 11, 29, 21, 20);

        private TestWorld World;
        private Act5Ship _service;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IPlayerRevivalService> _revival;
        private readonly List<ScriptedInstanceRun> _runs = [];
        private readonly Dictionary<Guid, MapInstance> _decks = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition { Deck = new DeckArea(22, 34, 3, 1) });
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadScriptAsync(Act5Ship.Script)).ReturnsAsync(script.Object);
            _scriptedInstances.Setup(s => s.InstantiateAsync(script.Object, MapInstanceType.NormalInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript loaded, MapInstanceType _, IInstanceRunHost host) => NewRun(loaded, host));
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>()))
                .Returns((Guid room) => _runs.FirstOrDefault(r => r.Rooms.Values.Contains(room)));
            var maps = World.Freeze<Mock<IMapInstanceAccessorService>>();
            maps.Setup(s => s.GetMapInstance(It.IsAny<Guid>())).Returns((Guid room) => _decks.GetValueOrDefault(room));
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _revival = World.Freeze<Mock<IPlayerRevivalService>>();
            _service = World.Create<Act5Ship>();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
            World.Clock.Reset(Sailing - Duration.FromSeconds(90));
        }

        private ScriptedInstanceRun NewRun(IInstanceScript script, IInstanceRunHost host)
        {
            var room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 148,
                    NameI18NKey = "ship",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.NormalInstance);
            var run = World.CreateInstanceRun(host, script, new Dictionary<int, MapInstance> { [0] = room });
            _runs.Add(run);
            _decks[room.MapInstanceId] = room;
            return run;
        }

        private Guid Deck => _runs.Single().Rooms.Values.Single();

        [TestMethod]
        public async Task PassengersOfTheSameSailingShareTheDeck()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = World.GetBaseMap(0);

            await _service.BoardAsync(_session);
            await _service.BoardAsync(other);

            Assert.AreEqual(1, _runs.Count);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(other, Deck, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        [TestMethod]
        public async Task TheNextSailingGetsANewDeck()
        {
            await _service.BoardAsync(_session);
            World.Clock.Reset(Sailing + Act5Ship.SailsEvery - Duration.FromSeconds(90));

            await _service.BoardAsync(_session);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task ADeckWhoseRunHasClosedIsMadeAgain()
        {
            await _service.BoardAsync(_session);
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns((ScriptedInstanceRun?)null);

            await _service.BoardAsync(_session);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task ALastMinuteBoarderIsNotToldAnyMinutes()
        {
            World.Clock.Reset(Sailing - Duration.FromSeconds(30));

            await _service.BoardAsync(_session);

            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, Deck, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        [TestMethod]
        public async Task ADeckWithoutAWalkableCellPutsThePassengerAtItsCorner()
        {
            await _service.BoardAsync(_session);

            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, Deck, 22, 34), Times.Once);
        }

        [TestMethod]
        public async Task NobodyBoardsFromAnInstance()
        {
            var instance = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map { MapId = 149, NameI18NKey = "ts", Data = [1, 0, 1, 0, 0] },
                Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);
            _session.Character.MapInstance = instance;

            await _service.BoardAsync(_session);

            Assert.AreEqual(0, _runs.Count);
        }

        [TestMethod]
        public async Task APassengerLeavesTheDeckForWhereTheyBoarded()
        {
            await _service.BoardAsync(_session);
            _session.Character.MapInstance = _decks[Deck];
            var (mapId, mapX, mapY) = (_session.Character.MapId, _session.Character.MapX, _session.Character.MapY);

            await _service.DisembarkAsync(_session);

            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, mapX, mapY), Times.Once);
        }

        [TestMethod]
        public async Task TheShipIsNamedAfterItsScriptAndCountsFromBoarding()
        {
            await _service.BoardAsync(_session);

            var host = _runs.Single().Host;
            Assert.AreEqual(Act5Ship.Script, host.Name);
            Assert.AreEqual(TimeSpan.FromSeconds(30), host.AlreadyElapsed);
        }

        [TestMethod]
        public async Task ASuccessfulCrossingLandsPassengersAtTheHarbour()
        {
            await _service.BoardAsync(_session);
            var host = _runs.Single().Host;

            await host.EndedAsync(_runs.Single(), EndStateType.Success);
            await host.ReturnAsync(_session);

            var landing = World.Spot(MapSpotType.Act5ShipLanding);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, landing.MapId, landing.MapX, landing.MapY), Times.Once);
        }

        [TestMethod]
        public async Task APassengerStillLyingOnTheDeckWakesAtTheirSavePointWhenTheShipLands()
        {
            await _service.BoardAsync(_session);
            var host = _runs.Single().Host;
            _session.Character.Fall();

            await host.EndedAsync(_runs.Single(), EndStateType.Success);
            await host.ReturnAsync(_session);

            _revival.Verify(s => s.AnswerAsync(_session, RevivalType.AtSavePoint), Times.Once);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
        }

        [TestMethod]
        public async Task AnUnfinishedCrossingSendsPassengersBack()
        {
            await _service.BoardAsync(_session);
            var host = _runs.Single().Host;
            var (mapId, mapX, mapY) = (_session.Character.MapId, _session.Character.MapX, _session.Character.MapY);

            await host.ReturnAsync(_session);

            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, mapX, mapY), Times.Once);
        }
    }
}
