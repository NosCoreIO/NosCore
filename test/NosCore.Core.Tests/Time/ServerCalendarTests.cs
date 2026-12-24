//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Core.Time;

namespace NosCore.Core.Tests.Time
{
    [TestClass]
    public class ServerCalendarTests
    {
        // Thirteen hours ahead of UTC in December, so its midnight is at 11:00 UTC.
        private static readonly ServerCalendar Auckland = new(DateTimeZoneProviders.Tzdb["Pacific/Auckland"]);

        [TestMethod]
        [DataRow(10, 59, 11, 0, false, DisplayName = "either side of the server's midnight")]
        [DataRow(23, 59, 24, 0, true, DisplayName = "either side of midnight UTC")]
        [DataRow(11, 0, 34, 59, true, DisplayName = "the first and the last minute of a server day")]
        public void ADayRunsFromMidnightToMidnightOnTheServersClock(int hour, int minute, int otherHour, int otherMinute, bool sameDay) =>
            Assert.AreEqual(sameDay, Auckland.IsSameDay(On20December(hour, minute), On20December(otherHour, otherMinute)));

        [TestMethod]
        public void TheDayStartsAtTheServersMidnight()
        {
            Assert.AreEqual(On20December(11, 0), Auckland.StartOfDay(On20December(11, 0)));
            Assert.AreEqual(On20December(-13, 0), Auckland.StartOfDay(On20December(10, 59)));
        }

        [TestMethod]
        public void TheMonthStartsAtTheServersMidnight()
        {
            var firstOfJanuary = Instant.FromUtc(2026, 12, 31, 11, 0);

            Assert.AreEqual(firstOfJanuary, Auckland.StartOfMonth(firstOfJanuary));
            Assert.AreEqual(Instant.FromUtc(2026, 11, 30, 11, 0), Auckland.StartOfMonth(firstOfJanuary - Duration.Epsilon));
            Assert.AreEqual(firstOfJanuary, Auckland.StartOfNextMonth(firstOfJanuary - Duration.Epsilon));
        }

        [TestMethod]
        public void ATimeOfDayIsLookedUpOnTheServersClock()
        {
            Assert.AreEqual(On20December(16, 0), Auckland.Last(new LocalTime(5, 0), On20December(16, 0)));
            Assert.AreEqual(On20December(-8, 0), Auckland.Last(new LocalTime(5, 0), On20December(15, 59)));
        }

        private static Instant On20December(int hour, int minute) =>
            Instant.FromUtc(2026, 12, 20, 0, 0) + Duration.FromHours(hour) + Duration.FromMinutes(minute);
    }
}
