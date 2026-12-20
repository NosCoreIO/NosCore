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
using SpecLight;
using Act5Ship = NosCore.GameObject.Services.Act5ShipService.Act5ShipService;

namespace NosCore.GameObject.Tests.Services.Act5ShipService
{
    [TestClass]
    public class Act5ShipServiceTests
    {
        private static readonly Instant Sailing = Instant.FromUtc(2026, 11, 29, 21, 20);

        private TestWorld World;
        private Act5Ship _service;
        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;
        private Mock<IMapChangeService> _mapChange;
        private readonly List<ScriptedInstanceRun> _runs = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition());
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _scriptedInstances.Setup(s => s.LoadScriptAsync(Act5Ship.Script)).ReturnsAsync(script.Object);
            _scriptedInstances.Setup(s => s.InstantiateAsync(script.Object, MapInstanceType.NormalInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript loaded, MapInstanceType _, IInstanceRunHost host) => NewRun(loaded, host));
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>()))
                .Returns((Guid room) => _runs.FirstOrDefault(r => r.Rooms.Values.Contains(room)));
            var maps = World.Freeze<Mock<IMapInstanceAccessorService>>();
            maps.Setup(s => s.GetMapInstance(It.IsAny<Guid>())).Returns((Guid room) =>
                _runs.SelectMany(r => r.Rooms.Values).Contains(room) ? World.GetBaseMap(0) : null);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<Act5Ship>();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
        }

        [TestMethod]
        public async Task APassengerBoardsBeforeTheShipSailsAndIsToldTheMinutesLeft()
        {
            await new Spec("Boarding 1m15s before the ship sails is free and is answered msgi 0 1593 4 1")
                .Given(ThePlayerHas_Gold, 0L)
                .And(TheClockIs_BeforeTheSailing, Duration.FromSeconds(75))
                .WhenAsync(Boarding)
                .Then(ThePlayerShouldBeTakenAboard)
                .And(TheyShouldBeTold_, Game18NConstString.ShipLeaveInMinutes)
                .And(TheMinutesLeftShouldBe_, 1L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheShipHasNotReturnedTwoAndAHalfMinutesBeforeItSails()
        {
            await new Spec("Boarding 2m25s before the ship sails is answered msgi 0 1305")
                .Given(TheClockIs_BeforeTheSailing, Duration.FromSeconds(145))
                .WhenAsync(Boarding)
                .Then(TheyShouldBeTold_, Game18NConstString.ShipHasNotReturnedYet)
                .And(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheShipHasNotReturnedFourMinutesBeforeItSails()
        {
            await new Spec("Boarding 3m59s before the ship sails is answered msgi 0 1305")
                .Given(TheClockIs_BeforeTheSailing, Duration.FromSeconds(239))
                .WhenAsync(Boarding)
                .Then(TheyShouldBeTold_, Game18NConstString.ShipHasNotReturnedYet)
                .And(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadPlayerCannotBoard()
        {
            await new Spec("A dead player stays where they are")
                .Given(ThePlayerIsDead)
                .And(TheClockIs_BeforeTheSailing, Duration.FromSeconds(75))
                .WhenAsync(Boarding)
                .Then(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingTheShipDoesNothingAshore()
        {
            await new Spec("Someone who is not aboard has no ship to leave")
                .WhenAsync(Leaving)
                .Then(ThePlayerShouldStillBeOnTheHarbour)
                .ExecuteAsync();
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
            var run = new ScriptedInstanceRun(host, script,
                new Dictionary<int, MapInstance> { [0] = room },
                new NpcMonsterCatalog([]),
                new RandomProvider(), World.Clock, World.SessionRegistry, World.Create<AggroService>(),
                World.Create<ItemThrowService>(), NullLogger.Instance,
                World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
            _runs.Add(run);
            return run;
        }

        private void ThePlayerHas_Gold(long gold) => _session.Character.Gold = gold;

        private void ThePlayerIsDead() => _session.Character.IsAlive = false;

        private void TheClockIs_BeforeTheSailing(Duration before) => World.Clock.Reset(Sailing - before);

        private Task Boarding() => _service.BoardAsync(_session);

        private Task Leaving() => _service.DisembarkAsync(_session);

        private void ThePlayerShouldStillBeOnTheHarbour() =>
            Assert.AreEqual(World.GetBaseMap(0).MapInstanceId, _session.Character.MapInstance.MapInstanceId);

        private void ThePlayerShouldBeTakenAboard() =>
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, _runs.Single().Rooms.Values.Single(),
                It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);

        private void TheyShouldBeTold_(Game18NConstString message) =>
            Assert.AreEqual(message, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void TheMinutesLeftShouldBe_(long minutes)
        {
            var told = _session.LastPackets.OfType<MsgiPacket>().Single();
            Assert.AreEqual((byte)4, told.ArgumentType);
            Assert.AreEqual(minutes, told.Game18NArguments.First());
        }

        private void NoShipShouldBeLaunched() =>
            _scriptedInstances.Verify(s => s.LoadScriptAsync(It.IsAny<string>()), Times.Never);
    }
}
