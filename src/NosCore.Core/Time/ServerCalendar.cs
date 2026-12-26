//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.Core.Time
{
    // The day and the month players live in are the ones of the clock their client shows, which runs on the
    // server's own time zone. Anything that starts again each day or month asks here.
    public sealed class ServerCalendar(DateTimeZone zone)
    {
        public static readonly ServerCalendar Local = new(DateTimeZoneProviders.Tzdb.GetSystemDefault());

        public LocalDateTime At(Instant instant) => instant.InZone(zone).LocalDateTime;

        public LocalDate DayOf(Instant instant) => At(instant).Date;

        public bool IsSameDay(Instant one, Instant other) => DayOf(one) == DayOf(other);

        // The last time the clock read that time of day, now included.
        public Instant Last(LocalTime time, Instant now)
        {
            var local = At(now);
            return ToInstant((local.TimeOfDay >= time ? local.Date : local.Date.PlusDays(-1)) + time);
        }

        public Instant StartOfDay(Instant now) => Last(LocalTime.Midnight, now);

        public Instant StartOfMonth(Instant now) => ToInstant(MonthOf(now).AtMidnight());

        // The last time the clock read that time on the first of a month, now included.
        public Instant StartOfMonth(Instant now, LocalTime time)
        {
            var month = MonthOf(now);
            return ToInstant((At(now) >= month + time ? month : month.PlusMonths(-1)) + time);
        }

        public Instant StartOfNextMonth(Instant now) => ToInstant(MonthOf(now).PlusMonths(1).AtMidnight());

        public Instant ToInstant(LocalDateTime local) => local.InZoneLeniently(zone).ToInstant();

        private LocalDate MonthOf(Instant now) => DayOf(now).With(DateAdjusters.StartOfMonth);
    }
}
