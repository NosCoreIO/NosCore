//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyDayTests
    {
        [TestMethod]
        [DataRow(4, 59, 9)]
        [DataRow(5, 0, 10)]
        [DataRow(23, 0, 10)]
        public void TheFamilysDayBeginsAtFiveInTheMorning(int hour, int minute, int startsOn)
        {
            var zone = DateTimeZoneProviders.Tzdb.GetSystemDefault();
            Instant At(int day, int h, int m) => zone.AtLeniently(new LocalDateTime(2026, 3, day, h, m)).ToInstant();

            Assert.AreEqual(At(startsOn, 5, 0), FamilyDay.StartOf(At(10, hour, minute)));
        }
    }
}
