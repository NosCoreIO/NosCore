//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.BazaarService
{
    public static class BazaarListingLifetime
    {
        public static Instant ExpiresAt(this BazaarItemDto listing) =>
            listing.DateStart.Plus(Duration.FromHours(listing.Duration));

        // An expired listing waits this long for its seller before it is deleted with whatever it holds.
        public static Instant DeletedAt(this BazaarItemDto listing) =>
            listing.ExpiresAt().Plus(Duration.FromDays(listing.MedalUsed ? 30 : 7));
    }
}
