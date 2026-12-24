//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Extensions;
using NosCore.Core.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.EventService
{
    // Starts each configured event's countdown so the event itself begins at its scheduled time.
    public sealed class EventSchedule(IEventService eventService, IClock clock,
        IOptions<WorldConfiguration> worldConfiguration, ILogger<EventSchedule> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time) : BackgroundService
    {
        // The longest the schedule sleeps before looking again, so a run that ends meanwhile is seen.
        private static readonly TimeSpan LookAgainAfter = TimeSpan.FromMinutes(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // The Act 4 channel only hosts Glacernon.
            var events = worldConfiguration.Value.Events;
            if (events.Count == 0 || worldConfiguration.Value.Act4Channel)
            {
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var now = clock.GetCurrentInstant();
                var due = events
                    .Select(e => (Event: e, Countdown: Countdown(e, now)))
                    .Where(e => e.Countdown != null)
                    .Select(e => (e.Event, Countdown: e.Countdown.GetValueOrDefault()))
                    .ToList();
                if (due.Count == 0)
                {
                    // An event that follows its previous run has no slot while that run is under way.
                    if (events.All(e => e.Gap == null))
                    {
                        return;
                    }

                    await Task.Delay(LookAgainAfter, time, stoppingToken);
                    continue;
                }

                var first = due.Min(e => e.Countdown);
                var wait = first - now;
                if (wait > Duration.Zero)
                {
                    await Task.Delay(Min(wait.ToTimeSpan(), LookAgainAfter), time, stoppingToken);
                    if (wait.ToTimeSpan() > LookAgainAfter)
                    {
                        continue;
                    }
                }

                // Events sharing a slot count down together, as the Instant Combat and the Rainbow Battle do.
                foreach (var (scheduled, _) in due.Where(e => e.Countdown == first))
                {
                    if (!eventService.TryStart(scheduled.Type, true))
                    {
                        logger.LogWarning(logLanguage[LogLanguageKey.EVENT_STILL_RUNNING], scheduled.Type);
                    }
                }

                // Never fire the same slot twice.
                await Task.Delay(TimeSpan.FromSeconds(1), time, stoppingToken);
            }
        }

        private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

        private Instant? Countdown(ScheduledEventConfiguration configuration, Instant now)
        {
            var countdown = eventService.CountdownLength(configuration.Type).ToTimeSpan();
            if (configuration.Gap is { } gap)
            {
                return eventService.FreeSince(configuration.Type) is { } ended
                    ? AfterGap(ended, gap, countdown)
                    : null;
            }

            return Start(configuration, now, countdown, ServerCalendar.Local);
        }

        // An event that follows its previous run: the countdown starts so the run begins Gap after
        // that one ended.
        public static Instant AfterGap(Instant ended, TimeSpan gap, TimeSpan countdown) =>
            ended.Plus(Duration.FromTimeSpan(gap - countdown));

        // The first countdown start strictly after now. The countdown is taken off the moment the event starts, not off
        // the time a clock shows: on the nights the clocks change, that time comes twice or not at all.
        public static Instant? Start(ScheduledEventConfiguration configuration, Instant now, TimeSpan countdown, ServerCalendar calendar)
        {
            // A week and a day reaches the next slot of an event kept to some days of the week.
            return Enumerable.Range(0, 8)
                .SelectMany(day => StartTimes(configuration, calendar.DayOf(now).PlusDays(day)))
                .Select(start => calendar.ToInstant(start).Minus(Duration.FromTimeSpan(countdown)))
                .Where(start => start > now)
                .OrderBy(start => start)
                .Cast<Instant?>()
                .FirstOrDefault();
        }

        private static IEnumerable<LocalDateTime> StartTimes(ScheduledEventConfiguration configuration, LocalDate day)
        {
            if (configuration.Days.Count > 0 && !configuration.Days.Contains(day.DayOfWeek.ToDayOfWeek()))
            {
                yield break;
            }

            foreach (var at in configuration.At)
            {
                yield return day.AtMidnight().PlusTicks(at.Ticks);
            }

            if (configuration.Every is not { } every || every <= TimeSpan.Zero)
            {
                yield break;
            }

            for (var time = configuration.Offset; time < TimeSpan.FromDays(1); time += every)
            {
                yield return day.AtMidnight().PlusTicks(time.Ticks);
            }
        }
    }
}
