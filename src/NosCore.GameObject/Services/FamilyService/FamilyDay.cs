//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NodaTime;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyDay
    {
        private static readonly LocalTime Reset = new(5, 0);

        public static Instant StartOf(Instant now)
        {
            var zone = DateTimeZoneProviders.Tzdb.GetSystemDefault();
            var local = now.InZone(zone).LocalDateTime;
            var day = local.TimeOfDay >= Reset ? local.Date : local.Date.PlusDays(-1);
            return zone.AtLeniently(day + Reset).ToInstant();
        }
    }
}
