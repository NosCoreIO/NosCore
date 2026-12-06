//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.FactionWarService;

// Contribution points and battle history start again with each month, when the faction bar's
// reset countdown runs out.
public static class GlacernonSeason
{
    public static Instant StartOf(Instant now)
    {
        var today = now.InUtc().Date;
        return new LocalDate(today.Year, today.Month, 1).AtStartOfDayInZone(DateTimeZone.Utc).ToInstant();
    }

    public static Instant NextStart(Instant now) =>
        StartOf(now).InUtc().LocalDateTime.PlusMonths(1).InUtc().ToInstant();

    public static bool IsCurrent(this CharacterDto character, Instant now) => character.Act4ResetAt >= StartOf(now);

    public static bool ResetAct4IfDue(this CharacterDto character, Instant now)
    {
        if (character.IsCurrent(now))
        {
            return false;
        }

        var hadHistory = character.Act4Points != 0 || character.Act4Kill != 0 || character.Act4Dead != 0;
        character.Act4Points = 0;
        character.Act4Kill = 0;
        character.Act4Dead = 0;
        character.Act4ResetAt = now;
        return hadHistory;
    }
}
