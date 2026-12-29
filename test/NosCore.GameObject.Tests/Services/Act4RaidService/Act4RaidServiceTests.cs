//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging.Events;
using Wolverine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Act4RaidType = NosCore.Packets.Enumerations.Act4RaidType;

namespace NosCore.GameObject.Tests.Services.Act4RaidService
{
    [TestClass]
    public class Act4RaidServiceTests
    {
        private const short StartX = 7;
        private const short StartY = 9;

        private TestWorld World;
        private MapSpotDto Gate => World.Spot(MapSpotType.Act4RaidGate);
        private ClientSession _session;
        private Mock<IFactionWarService> _factionWar;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IInstanceScript> _script;
        private readonly List<ScriptedInstanceRun> _runs = new();
        private GameObject.Services.Act4RaidService.Act4RaidService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.Act4Channel = true;
            _session = await World.CreateSessionAsync();
            var gateMap = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = Gate.MapId,
                    NameI18NKey = "gate",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.BaseMapInstance);
            _session.Character.MapInstance = gateMap;
            _session.Character.PositionX = Gate.MapX;
            _session.Character.PositionY = Gate.MapY;
            _session.Character.Faction = FactionType.Angel;
            _session.Character.Level = 70;
            _session.Character.EarnContribution(500, World.Clock.GetCurrentInstant());
            _session.Character.Family = new Family { FamilyId = 3 };

            _factionWar = World.Freeze<Mock<IFactionWarService>>();
            _factionWar.Setup(s => s.OpenRaid(FactionType.Angel)).Returns(Act4RaidType.Morcos);
            _factionWar.Setup(s => s.RaidClosesAt(FactionType.Angel))
                .Returns(World.Clock.GetCurrentInstant() + Duration.FromMinutes(40));
            _factionWar.Setup(s => s.RaidOpening(FactionType.Angel)).Returns(Guid.NewGuid());

            _script = new Mock<IInstanceScript>();
            _script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition
            {
                LevelMinimum = 50, StartX = StartX, StartY = StartY,
            });
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _instances.Setup(s => s.LoadScriptAsync(GameObject.Services.Act4RaidService.Act4RaidService.Script(Act4RaidType.Morcos)))
                .ReturnsAsync(_script.Object);
            _instances.Setup(s => s.InstantiateAsync(_script.Object, MapInstanceType.Act4Instance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript script, MapInstanceType _, IInstanceRunHost host) => NewRun(script, host));
            _instances.Setup(s => s.GetRun(It.IsAny<Guid>()))
                .Returns((Guid room) => _runs.FirstOrDefault(r => r.Rooms.Values.Contains(room)));
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<GameObject.Services.Act4RaidService.Act4RaidService>();
        }

        [TestMethod]
        public async Task AFamilyMemberAtTheOpenGateEntersTheRaid()
        {
            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            var room = _runs.Single().Rooms.Values.Single();
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, room, StartX, StartY), Times.Once);
            PacketAssert.AreEqual(new DgPacket { RaidType = Act4RaidType.Morcos, Urgency = 1, Seconds = 2400 },
                _session.LastPackets.OfType<DgPacket>().Single());
        }

        [TestMethod]
        public async Task ThePortalOnTheArrivalCellWaitsForThePlayersFirstStep()
        {
            var movement = World.Create<GameObject.Services.MovementService.MovementService>();
            World.Clock.AdvanceSeconds(1);

            await _service.UseGateAsync(_session, confirmed: true);
            World.Clock.AdvanceSeconds(10);
            Assert.AreEqual(PortalResult.TooSoon, movement.FindPortal(_session).Result);

            _session.Character.LastMove = World.Clock.GetCurrentInstant();
            Assert.AreNotEqual(PortalResult.TooSoon, movement.FindPortal(_session).Result);
        }

        [TestMethod]
        public async Task TheGateAsksBeforeTakingThePoints()
        {
            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: false));

            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new PreqPacket { Parameter = 1 },
                Question = Game18NConstString.ReputationPointsRequiredToEnter,
                ArgumentType = 4,
                Game18NArguments = { 500 },
            }, _session.LastPackets.OfType<QnaiPacket>().Single());
            Assert.AreEqual(500, _session.Character.Act4Points);
            NoOneEntered();
        }

        [TestMethod]
        public async Task EnteringCostsContributionPoints()
        {
            _session.Character.EarnContribution(120, World.Clock.GetCurrentInstant());

            await _service.UseGateAsync(_session, confirmed: true);

            Assert.AreEqual(120, _session.Character.Act4Points);
            PacketAssert.AreEqual(new ScrPacket { MonthlyCombatPoints = 620, CombatPointsLeft = 120 },
                _session.LastPackets.OfType<ScrPacket>().Single());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task APlayerShortOfPointsIsTurnedAway(bool confirmed)
        {
            _session.Character.Act4Points = 499;

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed));

            Assert.AreEqual(Game18NConstString.NotEnoughContributionToEnterRaid, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(499, _session.Character.Act4Points);
            NoOneEntered();
        }

        [TestMethod]
        public async Task AMemberRemovedWhileTheRaidOpensStaysOutAndPaysNothing()
        {
            _instances.Setup(s => s.InstantiateAsync(_script.Object, MapInstanceType.Act4Instance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript script, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _session.Character.Family = null;
                    return NewRun(script, host);
                });

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            Assert.AreEqual(Game18NConstString.FamilyMemberOnlyEnterDungeon, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(500, _session.Character.Act4Points);
            NoOneEntered();
        }

        [TestMethod]
        public async Task APlayerWhoDiesWhileTheRaidOpensStaysOutAndPaysNothing()
        {
            _instances.Setup(s => s.InstantiateAsync(_script.Object, MapInstanceType.Act4Instance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript script, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _session.Character.IsAlive = false;
                    return NewRun(script, host);
                });

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            Assert.AreEqual(500, _session.Character.Act4Points);
            NoOneEntered();
        }

        [TestMethod]
        public async Task TheLastHalfHourIsUrgent()
        {
            _factionWar.Setup(s => s.RaidClosesAt(FactionType.Angel))
                .Returns(World.Clock.GetCurrentInstant() + Duration.FromMinutes(20));

            await _service.UseGateAsync(_session, confirmed: true);

            PacketAssert.AreEqual(new DgPacket { RaidType = Act4RaidType.Morcos, Urgency = 2, Seconds = 1200 },
                _session.LastPackets.OfType<DgPacket>().Single());
        }

        [TestMethod]
        public async Task TheSameFamilyJoinsItsRunningRun()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = _session.Character.MapInstance;
            other.Character.PositionX = Gate.MapX;
            other.Character.PositionY = Gate.MapY;
            other.Character.Faction = FactionType.Angel;
            other.Character.Level = 70;
            other.Character.Act4Points = 500;
            other.Character.Family = new Family { FamilyId = 3 };

            await _service.UseGateAsync(_session, confirmed: true);
            await _service.UseGateAsync(other, confirmed: true);

            var room = _runs.Single().Rooms.Values.Single();
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(other, room, StartX, StartY), Times.Once);
        }

        [TestMethod]
        public async Task TheRunIsNotTornDownUnderAPlayerWhoHasPaidAndIsComingIn()
        {
            var tornDown = false;
            _mapChange.Setup(s => s.ChangeMapInstanceAsync(_session, It.IsAny<Guid>(), StartX, StartY))
                .Callback(() => tornDown = _runs.Single().TryCloseIfEmpty()).Returns(Task.CompletedTask);

            await _service.UseGateAsync(_session, confirmed: true);

            Assert.IsFalse(tornDown);
            Assert.IsTrue(_runs.Single().TryCloseIfEmpty(), "nobody is on the way in any more");
        }

        [TestMethod]
        public async Task AMemberComingInAsTheRunIsTornDownGetsANewOne()
        {
            await _service.UseGateAsync(_session, confirmed: true);
            _runs.Single().TryCloseIfEmpty();
            _session.Character.Act4Points = 500;

            await _service.UseGateAsync(_session, confirmed: true);

            Assert.AreEqual(2, _runs.Count);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, _runs[1].Rooms.Values.Single(), StartX, StartY), Times.Once);
        }

        [TestMethod]
        public async Task AFamilyThatHasWonStaysOutAfterARestart()
        {
            await _service.UseGateAsync(_session, confirmed: true);
            await TheFamilyWinsAsync(_runs.Single());
            _session.Character.Act4Points = 500;
            _service = World.Create<GameObject.Services.Act4RaidService.Act4RaidService>();

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            Assert.AreEqual(1, _runs.Count);
            Assert.AreEqual(500, _session.Character.Act4Points);
            Assert.AreEqual(Game18NConstString.PortalHasClosed, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task AWinIsStoredEvenWhenItsRewardFails()
        {
            World.Freeze<Mock<IMessageBus>>()
                .Setup(b => b.PublishAsync(It.IsAny<GlacernonRaidWonEvent>(), It.IsAny<DeliveryOptions?>()))
                .Throws(new TimeoutException());
            _service = World.Create<GameObject.Services.Act4RaidService.Act4RaidService>();
            await _service.UseGateAsync(_session, confirmed: true);
            var run = _runs.Single();

            await Assert.ThrowsExactlyAsync<TimeoutException>(() => run.Host.EndedAsync(run, EndStateType.Success));
            await _service.StoreWinsAsync();

            _session.Character.Act4Points = 500;
            _service = World.Create<GameObject.Services.Act4RaidService.Act4RaidService>();
            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));
            Assert.AreEqual(1, _runs.Count);
        }

        [TestMethod]
        public async Task AFamilyThatHasNotWonGoesBackInAfterARestart()
        {
            await _service.UseGateAsync(_session, confirmed: true);
            _session.Character.Act4Points = 500;
            _service = World.Create<GameObject.Services.Act4RaidService.Act4RaidService>();

            await _service.UseGateAsync(_session, confirmed: true);

            Assert.AreEqual(2, _runs.Count);
        }

        [TestMethod]
        public async Task AFamilyThatHasWonMayEnterTheNextOpening()
        {
            await _service.UseGateAsync(_session, confirmed: true);
            await TheFamilyWinsAsync(_runs.Single());
            _session.Character.Act4Points = 500;
            _factionWar.Setup(s => s.RaidOpening(FactionType.Angel)).Returns(Guid.NewGuid());

            await _service.UseGateAsync(_session, confirmed: true);
            await TheFamilyWinsAsync(_runs.Last());

            Assert.AreEqual(2, _runs.Count);
            Assert.AreEqual(1, (await World.Act4RaidWinDao.LoadAllAsync()).Count(), "the win of the earlier opening is forgotten");
        }

        [TestMethod]
        public async Task AWinOnAnOrdinaryChannelKeepsTheFamilyOutWithoutBeingStored()
        {
            World.WorldConfiguration.Value.Act4Channel = false;
            await _service.UseGateAsync(_session, confirmed: true);
            await TheFamilyWinsAsync(_runs.Single());
            _session.Character.Act4Points = 500;

            await _service.UseGateAsync(_session, confirmed: true);

            Assert.AreEqual(1, _runs.Count);
            Assert.AreEqual(500, _session.Character.Act4Points);
            Assert.AreEqual(0, (await World.Act4RaidWinDao.LoadAllAsync()).Count());
        }

        [TestMethod]
        public async Task AnotherFamilyGetsItsOwnRun()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = _session.Character.MapInstance;
            other.Character.PositionX = Gate.MapX;
            other.Character.PositionY = Gate.MapY;
            other.Character.Faction = FactionType.Angel;
            other.Character.Level = 70;
            other.Character.Act4Points = 500;
            other.Character.Family = new Family { FamilyId = 4 };

            await _service.UseGateAsync(_session, confirmed: true);
            await _service.UseGateAsync(other, confirmed: true);

            Assert.AreEqual(2, _runs.Count);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(other, _runs[1].Rooms.Values.Single(), StartX, StartY), Times.Once);
        }

        [TestMethod]
        public async Task APlayerWithoutAFamilyIsTurnedAway()
        {
            _session.Character.Family = null;

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            Assert.AreEqual(Game18NConstString.FamilyMemberOnlyEnterDungeon, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            NoOneEntered();
        }

        [TestMethod]
        public async Task APlayerUnderTheRaidsLevelIsTurnedAway()
        {
            _session.Character.Level = 49;

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.TooLowLevelToEntry,
                ArgumentType = 4,
                Game18NArguments = { 50 },
            }, _session.LastPackets.OfType<MsgiPacket>().Single());
            NoOneEntered();
        }

        [TestMethod]
        public async Task ARaidWithoutAScriptLetsNobodyIn()
        {
            _instances.Setup(s => s.LoadScriptAsync(It.IsAny<string>())).ReturnsAsync((IInstanceScript?)null);

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            NoOneEntered();
        }

        [TestMethod]
        public async Task ARunThatCannotStartClosesThePortal()
        {
            _instances.Setup(s => s.InstantiateAsync(It.IsAny<IInstanceScript>(), It.IsAny<MapInstanceType>(), It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((ScriptedInstanceRun?)null);

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));

            Assert.AreEqual(500, _session.Character.Act4Points);
            Assert.AreEqual(Game18NConstString.PortalHasClosed, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            NoOneEntered();
        }

        [TestMethod]
        public async Task TheGateIsShutWhileTheSidesRaidIsClosed()
        {
            _factionWar.Setup(s => s.OpenRaid(FactionType.Angel)).Returns((Act4RaidType?)null);

            Assert.IsFalse(await _service.UseGateAsync(_session, confirmed: true));

            NoOneEntered();
        }

        [TestMethod]
        public async Task TheGateIsOutOfReachFromAfar()
        {
            _session.Character.PositionX = (short)(Gate.MapX + 3);

            Assert.IsFalse(await _service.UseGateAsync(_session, confirmed: true));

            NoOneEntered();
        }

        [TestMethod]
        public async Task TheGateIsOnlyOnTheRaidMap()
        {
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);

            Assert.IsFalse(await _service.UseGateAsync(_session, confirmed: true));

            NoOneEntered();
        }

        private async Task TheFamilyWinsAsync(ScriptedInstanceRun run)
        {
            await run.RunHostAsync(() =>
            {
                run.Succeed();
                return Task.CompletedTask;
            });
            await _service.StoreWinsAsync();
        }

        private void NoOneEntered() => _mapChange.Verify(s => s.ChangeMapInstanceAsync(It.IsAny<ClientSession>(),
            It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private ScriptedInstanceRun NewRun(IInstanceScript script, IInstanceRunHost host)
        {
            var room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 4202,
                    NameI18NKey = "raid",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.Act4Instance);
            var run = World.CreateInstanceRun(host, script, new Dictionary<int, MapInstance> { [0] = room });
            _runs.Add(run);
            return run;
        }
    }
}
