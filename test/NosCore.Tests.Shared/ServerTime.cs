//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.Time;

namespace NosCore.Tests.Shared
{
    // Days and months turn on the server's own clock, so a test about them names its times on that clock
    // and passes in any time zone.
    public static class ServerTime
    {
        public static Instant At(int year, int month, int day, int hour, int minute, int second = 0) =>
            ServerCalendar.Local.ToInstant(new LocalDateTime(year, month, day, hour, minute, second));
    }
}
