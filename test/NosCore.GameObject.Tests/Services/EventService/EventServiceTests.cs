//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.Act4ShipService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.IceBreakerService;
using NosCore.GameObject.Services.InstantCombatService;
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Tests.Shared;
using SpecLight;
using IceBreaker = NosCore.GameObject.Services.IceBreakerService.IceBreakerService;
using Events = NosCore.GameObject.Services.EventService.EventService;

namespace NosCore.GameObject.Tests.Services.EventService
{
    [TestClass]
    public class EventServiceTests
    {
        private TestWorld World;
        private Mock<IInstantCombatService> InstantCombat;
        private Mock<IIceBreakerService> IceBreakers;
        private Mock<ILandOfDeathService> LandOfDeath;
        private Mock<ITalentArenaService> TalentArena;
        private Mock<IAct4ShipService> Act4Ship;
        private Mock<IRainbowBattleService> RainbowBattle;
        private Mock<IEventService> ScheduledEvents;
        private bool _started;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            InstantCombat = World.Freeze<Mock<IInstantCombatService>>();
            IceBreakers = World.Freeze<Mock<IIceBreakerService>>();
            LandOfDeath = World.Freeze<Mock<ILandOfDeathService>>();
            TalentArena = World.Freeze<Mock<ITalentArenaService>>();
            Act4Ship = World.Freeze<Mock<IAct4ShipService>>();
            RainbowBattle = World.Freeze<Mock<IRainbowBattleService>>();
        }

        [TestMethod]
        public async Task EachEventStartsItsOwnService()
        {
            await new Spec("Each event type starts the service that runs it")
                .Given(EveryServiceAgreesToStart)
                .When(Starting_WithACountdown, EventType.InstantCombat)
                .And(Starting_WithACountdown, EventType.IceBreaker)
                .And(Starting_WithACountdown, EventType.LandOfDeath)
                .And(Starting_WithACountdown, EventType.TalentArena)
                .And(Starting_WithACountdown, EventType.MasterArena)
                .And(Starting_WithACountdown, EventType.Act4Ship)
                .And(Starting_WithACountdown, EventType.RainbowBattle)
                .Then(EveryServiceShouldHaveBeenStartedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusalIsPassedOn()
        {
            await new Spec("An event that is already running reports that it did not start")
                .Given(TheIceBreakerIsAlreadyRunning)
                .When(StartingTheIceBreakerWithoutACountdown)
                .Then(ItShouldReportNotStarted)
                .And(TheIceBreakerShouldHaveBeenAskedWithoutACountdown)
                .ExecuteAsync();
        }

        [TestMethod]
        public void EventsWithoutACountdownStartAtTheirTime()
        {
            var events = World.Create<Events>();
            Assert.AreEqual(Duration.Zero, events.CountdownLength(EventType.LandOfDeath));
            Assert.AreEqual(Duration.Zero, events.CountdownLength(EventType.TalentArena));
            Assert.AreEqual(Duration.Zero, events.CountdownLength(EventType.MasterArena));
            Assert.AreEqual(Duration.FromTimeSpan(IceBreaker.CountdownLength),
                events.CountdownLength(EventType.IceBreaker));
        }

        [TestMethod]
        public void AnUnknownEventIsRefused()
        {
            var events = World.Create<Events>();
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => events.TryStart((EventType)250, true));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => events.CountdownLength((EventType)250));
        }

        [TestMethod]
        public async Task TheScheduleStartsAnEventWhenItsCountdownIsDue()
        {
            await new Spec("A scheduled event is started once its countdown time comes")
                .Given(AnEventIsScheduledEveryHour)
                .WhenAsync(TheScheduleRunsFor_Minutes, 61)
                .Then(TheScheduledEventShouldHaveStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGlacernonChannelRunsNoSchedule()
        {
            await new Spec("The Act 4 channel never starts scheduled events")
                .Given(AnEventIsScheduledEveryHour)
                .And(ThisIsTheAct4Channel)
                .WhenAsync(TheScheduleRunsFor_Minutes, 61)
                .Then(NoScheduledEventShouldHaveStarted)
                .ExecuteAsync();
        }

        private void EveryServiceAgreesToStart()
        {
            InstantCombat.Setup(s => s.TryStart(true)).Returns(true);
            IceBreakers.Setup(s => s.TryStart(true)).Returns(true);
            LandOfDeath.Setup(s => s.TryStart()).Returns(true);
            TalentArena.Setup(s => s.TryStart()).Returns(true);
            TalentArena.Setup(s => s.TryStartMasters()).Returns(true);
            Act4Ship.Setup(s => s.TryStart()).Returns(true);
            RainbowBattle.Setup(s => s.TryStart(true)).Returns(true);
        }

        private void TheIceBreakerIsAlreadyRunning() => IceBreakers.Setup(s => s.TryStart(It.IsAny<bool>())).Returns(false);

        private void Starting_WithACountdown(EventType type) => Assert.IsTrue(World.Create<Events>().TryStart(type, true));

        private void StartingTheIceBreakerWithoutACountdown() =>
            _started = World.Create<Events>().TryStart(EventType.IceBreaker, false);

        private void ItShouldReportNotStarted() => Assert.IsFalse(_started);

        private void TheIceBreakerShouldHaveBeenAskedWithoutACountdown() => IceBreakers.Verify(s => s.TryStart(false), Times.Once);

        private void EveryServiceShouldHaveBeenStartedOnce()
        {
            InstantCombat.Verify(s => s.TryStart(true), Times.Once);
            IceBreakers.Verify(s => s.TryStart(true), Times.Once);
            LandOfDeath.Verify(s => s.TryStart(), Times.Once);
            TalentArena.Verify(s => s.TryStart(), Times.Once);
            TalentArena.Verify(s => s.TryStartMasters(), Times.Once);
            Act4Ship.Verify(s => s.TryStart(), Times.Once);
            RainbowBattle.Verify(s => s.TryStart(true), Times.Once);
        }

        private void AnEventIsScheduledEveryHour()
        {
            ScheduledEvents = World.Freeze<Mock<IEventService>>();
            ScheduledEvents.Setup(s => s.CountdownLength(EventType.InstantCombat)).Returns(Duration.FromMinutes(5));
            ScheduledEvents.Setup(s => s.TryStart(EventType.InstantCombat, true)).Returns(true);
            World.WorldConfiguration.Value.Events =
                [new ScheduledEventConfiguration { Type = EventType.InstantCombat, Every = TimeSpan.FromHours(1) }];
        }

        private void ThisIsTheAct4Channel() => World.WorldConfiguration.Value.Act4Channel = true;

        private async Task TheScheduleRunsFor_Minutes(int minutes)
        {
            using var schedule = World.Create<EventSchedule>();
            await schedule.StartAsync(CancellationToken.None);
            for (var minute = 0; minute < minutes; minute++)
            {
                await Task.Delay(5);
                World.Clock.AdvanceMinutes(1);
            }

            await Task.Delay(50);
            await schedule.StopAsync(CancellationToken.None);
        }

        private void TheScheduledEventShouldHaveStarted() =>
            ScheduledEvents.Verify(s => s.TryStart(EventType.InstantCombat, true), Times.AtLeastOnce);

        private void NoScheduledEventShouldHaveStarted() =>
            ScheduledEvents.Verify(s => s.TryStart(It.IsAny<EventType>(), It.IsAny<bool>()), Times.Never);
    }
}
