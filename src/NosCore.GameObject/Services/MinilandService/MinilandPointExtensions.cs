//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MinilandPointService;
using NodaTime;
using System;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.MinilandService
{
    public static class MinilandPointExtensions
    {
        public static Instant LastDailyReset(Instant now)
        {
            return now.InUtc().Date.AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
        }

        // Points are not topped up: whatever is left at the reset is replaced by the daily allowance.
        // Returns the reputation the closed day's visits earned the owner, or null when no reset was due.
        public static long? RefreshDailyPoints(this MinilandDto miniland, Instant now, IMinilandPointService points)
        {
            if (miniland.MinilandPointRefreshedAt >= LastDailyReset(now))
            {
                return null;
            }

            var earned = (long)miniland.DailyVisitCount * points.ReputationPerVisit;
            miniland.MinilandPoint = points.DailyPoints;
            miniland.DailyVisitCount = 0;
            miniland.MinilandPointRefreshedAt = now;
            return earned;
        }
    }
}
