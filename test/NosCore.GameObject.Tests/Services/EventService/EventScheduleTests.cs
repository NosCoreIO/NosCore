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
using Moq;
using NosCore.Tests.Shared;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Core.Time;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.EventService;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.EventService
{
    [TestClass]
    public class EventScheduleTests
    {
        private static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
        private ScheduledEventConfiguration _event = new();
        private static readonly ServerCalendar Paris = new(DateTimeZoneProviders.Tzdb["Europe/Paris"]);
        private Instant? _countdown;

        [TestMethod]
        public void AnIntervalCountsFromMidnight()
        {
            new Spec("An event every two hours has its countdown five minutes before the next even hour")
                .Given(AnEventEvery_HoursShiftedBy_Minutes, 2, 0)
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 13, 13, 0))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 13, 13, 55))
                .Execute();
        }

        [TestMethod]
        public void TheLastSlotOfTheDayRollsOverToTomorrow()
        {
            new Spec("After the last slot of the day the next countdown is tomorrow's first")
                .Given(AnEventEvery_HoursShiftedBy_Minutes, 2, 0)
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 13, 23, 56))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 14, 1, 55))
                .Execute();
        }

        [TestMethod]
        public void DailyTimesAreKeptAsGiven()
        {
            new Spec("An event listed at 14:00 and 19:00 counts down before whichever comes next")
                .Given(AnEventAt_And_, new TimeSpan(14, 0, 0), new TimeSpan(19, 0, 0))
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 13, 14, 30))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 13, 18, 55))
                .Execute();
        }

        [TestMethod]
        public void AnEventKeptToSomeDaysWaitsForTheNextOfThem()
        {
            new Spec("A weekend event at 15:00 looked up on a Friday counts down on Saturday")
                .Given(AWeekendEventAt_, new TimeSpan(15, 0, 0))
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 13, 16, 0))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 14, 14, 55))
                .Execute();
        }

        [TestMethod]
        public void AnEventKeptToSomeDaysRunsAgainTheNextDayItIsAllowed()
        {
            new Spec("A weekend event at 15:00 looked up after Saturday's start counts down on Sunday")
                .Given(AWeekendEventAt_, new TimeSpan(15, 0, 0))
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 14, 15, 30))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 15, 14, 55))
                .Execute();
        }

        [TestMethod]
        public void AnEventKeptToSomeDaysIsFoundFromEarlyInTheWeek()
        {
            new Spec("A weekend event at 15:00 looked up on a Monday counts down on Saturday")
                .Given(AWeekendEventAt_, new TimeSpan(15, 0, 0))
                .When(LookingForTheNextCountdownAt_, new LocalDateTime(2026, 11, 16, 9, 0))
                .Then(TheCountdownShouldStartAt_, new LocalDateTime(2026, 11, 21, 14, 55))
                .Execute();
        }

        [TestMethod]
        public void ASlotAfterTheRepeatedHourCountsDownOnceInItsSecondPass()
        {
            new Spec("When 02:00 to 03:00 comes twice, the 03:00 event counts down in the second pass")
                .Given(AnEventEvery_HoursShiftedBy_Minutes, 1, 0)
                .When(LookingInParisAt_, Instant.FromUtc(2026, 10, 25, 0, 30))
                .Then(TheCountdownShouldStartAtTheInstant_, Instant.FromUtc(2026, 10, 25, 1, 55))
                .Execute();
        }

        [TestMethod]
        public void ASlotDoesNotCountDownAgainInTheRepeatedHour()
        {
            new Spec("Once the 03:00 countdown has started in the repeated hour, the next one is for 04:00")
                .Given(AnEventEvery_HoursShiftedBy_Minutes, 1, 0)
                .When(LookingInParisAt_, Instant.FromUtc(2026, 10, 25, 1, 55, 1))
                .Then(TheCountdownShouldStartAtTheInstant_, Instant.FromUtc(2026, 10, 25, 2, 55))
                .Execute();
        }

        [TestMethod]
        public void ASlotAfterTheSkippedHourKeepsItsCountdown()
        {
            new Spec("When the clock jumps from 02:00 to 03:00, the 03:00 event still counts down five minutes before")
                .Given(AnEventEvery_HoursShiftedBy_Minutes, 3, 0)
                .When(LookingInParisAt_, Instant.FromUtc(2026, 3, 29, 0, 30))
                .Then(TheCountdownShouldStartAtTheInstant_, Instant.FromUtc(2026, 3, 29, 0, 55))
                .Execute();
        }

        [TestMethod]
        public void AnEventAfterAGapCountsFromThePreviousEnd()
        {
            new Spec("An Icebreaker 40 min 15 s after one that ended at 16:18:56 counts down from 16:54:11")
                .When(LookingForTheCountdownAfterARunThatEndedAt_, Instant.FromUtc(2026, 11, 29, 16, 18, 56))
                .Then(TheGapCountdownShouldStartAt_, Instant.FromUtc(2026, 11, 29, 16, 54, 11))
                .Execute();
        }

        [TestMethod]
        public async Task AnEventAfterAGapStartsAgainOnceTheRunUnderWayHasEnded()
        {
            await new Spec("A schedule holding only the Icebreaker keeps waiting while one is under way, and starts the next once it has ended")
                .GivenAsync(OnlyTheIcebreakerIsScheduledWhileOneIsUnderWay)
                .When(TheRunUnderWayEndsAGapAgo)
                .ThenAsync(TheNextIcebreakerShouldStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventDueWhileAnotherStartsIsNotSkipped()
        {
            await new Spec("An Icebreaker due half a second after the Instant Combat starts its countdown is not skipped by it")
                .GivenAsync(TheInstantCombatIsDueInTenSecondsAndTheIcebreakerHalfASecondLater)
                .WhenAsync(SecondsPass_, 14)
                .ThenAsync(_ShouldHaveStartedOnce, EventType.InstantCombat)
                .AndAsync(_ShouldHaveStartedOnce, EventType.IceBreaker)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventPassedByALateWakeUpStillStarts()
        {
            await new Spec("Two events whose countdowns were both passed when the schedule wakes up start then, once each")
                .GivenAsync(TheInstantCombatIsDueInTenSecondsAndTheSheepFarmThreeSecondsLater)
                .WhenAsync(TheScheduleWakesUpAfter_Seconds, 20)
                .AndAsync(SecondsPass_, 5)
                .ThenAsync(_ShouldHaveStartedOnce, EventType.InstantCombat)
                .AndAsync(_ShouldHaveStartedOnce, EventType.SheepFarm)
                .ExecuteAsync();
        }

        private Task TheInstantCombatIsDueInTenSecondsAndTheIcebreakerHalfASecondLater() =>
            ScheduleAsync(now => [SlotAt(EventType.InstantCombat, now.PlusSeconds(10)), SlotAt(EventType.IceBreaker, now.PlusMilliseconds(10_500))]);

        private Task TheInstantCombatIsDueInTenSecondsAndTheSheepFarmThreeSecondsLater() =>
            ScheduleAsync(now => [SlotAt(EventType.InstantCombat, now.PlusSeconds(10)), SlotAt(EventType.SheepFarm, now.PlusSeconds(13))]);

        private static ScheduledEventConfiguration SlotAt(EventType type, LocalDateTime at) =>
            new() { Type = type, At = [TimeSpan.FromTicks(at.TimeOfDay.TickOfDay)] };

        private async Task ScheduleAsync(Func<LocalDateTime, List<ScheduledEventConfiguration>> events)
        {
            _world = await TestWorld.CreateAsync();
            _world.WorldConfiguration.Value.Act4Channel = false;
            var now = _world.Clock.GetCurrentInstant().InZone(DateTimeZoneProviders.Tzdb.GetSystemDefault()).LocalDateTime;
            _world.WorldConfiguration.Value.Events = events(now);
            _events = _world.Freeze<Mock<IEventService>>();
            _events.Setup(s => s.TryStart(It.IsAny<EventType>(), true)).Returns(true);
            var armed = _world.Clock.ArmedTimers;
            await _world.Create<EventSchedule>().StartAsync(CancellationToken.None);
            await _world.Clock.WhenArmedAsync(armed);
        }

        private async Task SecondsPass_(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                await TheScheduleWakesUpAfter_Seconds(1);
            }
        }

        private async Task TheScheduleWakesUpAfter_Seconds(int seconds)
        {
            _world.Clock.AdvanceSeconds(seconds);
            await Task.Delay(20);
        }

        private async Task _ShouldHaveStartedOnce(EventType type)
        {
            for (var i = 0; i < 300 && !_events.Invocations.Any(c => c.Method.Name == nameof(IEventService.TryStart) && Equals(c.Arguments[0], type)); i++)
            {
                await Task.Delay(10);
            }

            _events.Verify(s => s.TryStart(type, true), Times.Once);
        }

        private TestWorld _world;
        private Mock<IEventService> _events;
        private Instant? _freeSince;

        private async Task OnlyTheIcebreakerIsScheduledWhileOneIsUnderWay()
        {
            _world = await TestWorld.CreateAsync();
            _world.WorldConfiguration.Value.Act4Channel = false;
            _world.WorldConfiguration.Value.Events = new List<ScheduledEventConfiguration>
            {
                new() { Type = EventType.IceBreaker, Gap = new TimeSpan(0, 40, 15) },
            };
            _events = _world.Freeze<Mock<IEventService>>();
            _events.Setup(s => s.CountdownLength(EventType.IceBreaker)).Returns(Duration.FromTimeSpan(FiveMinutes));
            _events.Setup(s => s.FreeSince(EventType.IceBreaker)).Returns(() => _freeSince);
            var schedule = _world.Create<EventSchedule>();
            var armed = _world.Clock.ArmedTimers;
            await schedule.StartAsync(CancellationToken.None);
            await _world.Clock.WhenArmedAsync(armed);
            Assert.IsFalse(schedule.ExecuteTask.NotNull().IsCompleted);
        }

        private void TheRunUnderWayEndsAGapAgo()
        {
            _freeSince = _world.Clock.GetCurrentInstant().Minus(Duration.FromTimeSpan(new TimeSpan(0, 40, 15)));
            _world.Clock.AdvanceSeconds(60);
        }

        private async Task TheNextIcebreakerShouldStart()
        {
            for (var i = 0; i < 300 && _events.Invocations.All(c => c.Method.Name != nameof(IEventService.TryStart)); i++)
            {
                await Task.Delay(10);
            }

            _events.Verify(s => s.TryStart(EventType.IceBreaker, true), Times.Once);
        }

        private Instant _gapCountdown;

        private void LookingForTheCountdownAfterARunThatEndedAt_(Instant ended) =>
            _gapCountdown = EventSchedule.AfterGap(ended, new TimeSpan(0, 40, 15), FiveMinutes);

        private void TheGapCountdownShouldStartAt_(Instant expected) => Assert.AreEqual(expected, _gapCountdown);

        private void AWeekendEventAt_(TimeSpan at) =>
            _event = new ScheduledEventConfiguration
            {
                Type = EventType.MasterArena,
                Days = new List<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday },
                At = new List<TimeSpan> { at },
            };

        private void AnEventEvery_HoursShiftedBy_Minutes(int hours, int minutes) =>
            _event = new ScheduledEventConfiguration
            {
                Type = EventType.InstantCombat,
                Every = TimeSpan.FromHours(hours),
                Offset = TimeSpan.FromMinutes(minutes),
            };

        private void AnEventAt_And_(TimeSpan first, TimeSpan second) =>
            _event = new ScheduledEventConfiguration
            {
                Type = EventType.InstantCombat,
                At = new List<TimeSpan> { first, second },
            };

        private void LookingForTheNextCountdownAt_(LocalDateTime now) =>
            LookingInParisAt_(Paris.ToInstant(now));

        private void LookingInParisAt_(Instant now) => _countdown = EventSchedule.Start(_event, now, FiveMinutes, Paris);

        private void TheCountdownShouldStartAt_(LocalDateTime expected) => TheCountdownShouldStartAtTheInstant_(Paris.ToInstant(expected));

        private void TheCountdownShouldStartAtTheInstant_(Instant expected) => Assert.AreEqual(expected, _countdown);
    }
}
