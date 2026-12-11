//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;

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

    public static bool ResetAct4IfDue(ref Act4RecordComponent record, Instant now)
    {
        if (record.Act4ResetAt >= StartOf(now))
        {
            return false;
        }

        var hadHistory = record.Act4Points != 0 || record.Act4Kill != 0 || record.Act4Dead != 0;
        record = new Act4RecordComponent(0, 0, 0, now);
        return hadHistory;
    }

    public static bool ResetAct4IfDue(this PlayerComponentBundle character, Instant now)
    {
        var cleared = false;
        character.Update((ref Act4RecordComponent record) => cleared = ResetAct4IfDue(ref record, now));
        return cleared;
    }
}
