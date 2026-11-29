//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.TalentArenaService
{
    // Master points and Arena of Masters entries are cleared when a new month begins.
    public static class MasterArenaSeason
    {
        public static Instant StartOf(Instant now)
        {
            var today = now.InUtc().Date;
            return new LocalDate(today.Year, today.Month, 1).AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
        }

        public static bool IsMasterArenaResetDue(this CharacterDto character, Instant now) =>
            character.MasterArenaResetAt < StartOf(now);

        public static bool ResetMasterArenaIfDue(this CharacterDto character, Instant now)
        {
            if (!character.IsMasterArenaResetDue(now))
            {
                return false;
            }

            character.MasterPoints = 0;
            character.MasterTicket = 0;
            character.MasterArenaResetAt = now;
            return true;
        }
    }
}
