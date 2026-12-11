//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using LandOfDeath = NosCore.GameObject.Services.LandOfDeathService.LandOfDeathService;

namespace NosCore.GameObject.Tests.Services.LandOfDeathService
{
    [TestClass]
    public class LandOfDeathLandTests
    {
        private const short EntranceX = 153;
        private const short EntranceY = 145;

        private sealed class OneRoomLand : InstanceScript
        {
            public OneRoomLand() => Definition = InstanceDefinitionBuilder.Named(0, LandOfDeath.Script, LandOfDeath.Script)
                .ForLevels(55, 99)
                .StartingAt(EntranceX, EntranceY)
                .WithRoom(TestWorld.TestMapId, out _)
                .Build();
        }

        private TestWorld World;
        private LandOfDeath _service;
        private MapInstance _map;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<IMapChangeService> _mapChange;
        private readonly List<ScriptedInstanceRun> _runs = new();
        private ClientSession _first;
        private ClientSession _second;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoomLand();
            _instances.Setup(s => s.LoadScriptAsync(LandOfDeath.Script)).ReturnsAsync(script);
            _instances.Setup(s => s.InstantiateAsync(script, MapInstanceType.LodInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    var run = new ScriptedInstanceRun(
                        host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map },
                        new GameObject.Services.BattleService.NpcMonsterCatalog([]), new GameObject.Services.BattleService.RandomProvider(), World.Clock,
                        World.SessionRegistry, World.Create<GameObject.Services.BattleService.AggroService>(),
                        World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30));
                    _runs.Add(run);
                    return run;
                });
            _instances.Setup(s => s.GetRun(_map.MapInstanceId)).Returns(() => _runs.LastOrDefault());
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<LandOfDeath>();

            _first = await JoinAsync(1);
            _second = await JoinAsync(1);
            var armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_service.TryStart());
            Assert.IsTrue(SpinWait.SpinUntil(() => World.Clock.ArmedTimers > armed, TimeSpan.FromSeconds(5)));
        }

        private async Task<ClientSession> JoinAsync(long familyId)
        {
            var session = await World.CreateSessionAsync();
            session.Character.MapInstance = World.GetBaseMap(0);
            session.Character.Level = 60;
            session.Character.Family = new Family { FamilyId = familyId, Name = $"Family{familyId}" };
            return session;
        }

        private void MovedIntoTheLand(ClientSession session, Times times) =>
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(session, _map.MapInstanceId, EntranceX, EntranceY), times);

        [TestMethod]
        public async Task AFamilyMemberIsTakenToTheLandsEntrance()
        {
            await _service.EnterAsync(_first);

            MovedIntoTheLand(_first, Times.Once());
            Assert.AreEqual(1, _runs.Count);
        }

        [TestMethod]
        public async Task TheSecondMemberJoinsTheSameLand()
        {
            await _service.EnterAsync(_first);
            await _service.EnterAsync(_second);

            MovedIntoTheLand(_second, Times.Once());
            Assert.AreEqual(1, _runs.Count);
        }

        [TestMethod]
        public async Task ALandThatHasClosedIsMadeAgainForTheNextArrival()
        {
            await _service.EnterAsync(_first);
            _instances.Setup(s => s.GetRun(_map.MapInstanceId)).Returns((ScriptedInstanceRun?)null);

            await _service.EnterAsync(_second);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task TheLandIsNamedAfterItsScriptAndCountsFromTheGateOpening()
        {
            await _service.EnterAsync(_first);
            World.Clock.AdvanceMinutes(4);

            var host = _runs.Single().Host;
            Assert.AreEqual(LandOfDeath.Script, host.Name);
            Assert.AreEqual(TimeSpan.FromMinutes(4), host.AlreadyElapsed);
        }

        [TestMethod]
        public async Task LeavingTheLandRevivesAFallenPlayerAndSendsThemHome()
        {
            await _service.EnterAsync(_first);
            _first.Character.Hp = 0;
            _first.Character.IsAlive = false;

            await _runs.Single().Host.ReturnAsync(_first);

            Assert.IsTrue(_first.Character.IsAlive);
            var (mapId, mapX, mapY) = (_first.Character.MapId, _first.Character.MapX, _first.Character.MapY);
            _mapChange.Verify(s => s.ChangeMapAsync(_first, mapId, mapX, mapY), Times.Once);
            Assert.IsTrue(_first.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.OutOfLandOfDeath));
        }

        [TestMethod]
        public void TheGateClosesOnceItsTimeIsUp()
        {
            World.Clock.Advance(NodaTime.Duration.FromTimeSpan(LandOfDeath.GateOpenFor));

            Assert.IsTrue(SpinWait.SpinUntil(() => !_service.IsGateOpen, TimeSpan.FromSeconds(5)));
            Assert.IsTrue(_service.TryStart());
        }

        [TestMethod]
        public async Task APlayerWhoDoesNotAnswerIsSentBackToTheEntrance()
        {
            _first.Character.Hp = 0;
            _first.Character.IsAlive = false;
            var armed = World.Clock.ArmedTimers;
            await _service.AskReviveAsync(_first.Character);
            Assert.IsTrue(SpinWait.SpinUntil(() => World.Clock.ArmedTimers > armed, TimeSpan.FromSeconds(5)));

            World.Clock.Advance(NodaTime.Duration.FromTimeSpan(LandOfDeath.ReviveTimeout));

            Assert.IsTrue(SpinWait.SpinUntil(() => _first.Character.IsAlive, TimeSpan.FromSeconds(5)));
            Assert.IsTrue(SpinWait.SpinUntil(
                () => _first.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.ReturnToEntranceLandOfDeath),
                TimeSpan.FromSeconds(5)));
        }

        [TestMethod]
        public async Task APlayerRevivedBeforeTheTimeoutStaysWhereTheyAre()
        {
            _first.Character.Hp = 0;
            _first.Character.IsAlive = false;
            var armed = World.Clock.ArmedTimers;
            await _service.AskReviveAsync(_first.Character);
            Assert.IsTrue(SpinWait.SpinUntil(() => World.Clock.ArmedTimers > armed, TimeSpan.FromSeconds(5)));
            _first.Character.Hp = 10;

            World.Clock.Advance(NodaTime.Duration.FromTimeSpan(LandOfDeath.ReviveTimeout));
            await Task.Delay(200);

            _mapChange.Verify(s => s.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
        }
    }
}
