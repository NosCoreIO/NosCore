//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Core.Time;
using NodaTime;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyDay
    {
        private static readonly LocalTime Reset = new(5, 0);

        public static Instant StartOf(Instant now) => ServerCalendar.Local.Last(Reset, now);
    }
}
