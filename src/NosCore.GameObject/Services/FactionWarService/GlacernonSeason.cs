//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FactionWarService;

// Contribution points and battle history start again with each month, when the faction bar's
// reset countdown runs out.
public static class GlacernonSeason
{
    public static bool IsCurrent(this CharacterDto character, Instant now) => character.Act4ResetAt >= ServerCalendar.Local.StartOfMonth(now);

    // Whoever has not logged in since the reset still holds last month's points as this month's.
    public static int LastMonthPoints(this CharacterDto character, Instant now) =>
        character.IsCurrent(now) ? character.LastMonthAct4Points
        : character.Act4ResetAt >= StartOfLastMonth(now) ? character.MonthlyAct4Points : 0;

    private static Instant StartOfLastMonth(Instant now) =>
        ServerCalendar.Local.StartOfMonth(ServerCalendar.Local.StartOfMonth(now) - Duration.Epsilon);

    public static bool ResetAct4IfDue(ref Act4RecordComponent record, Instant now)
    {
        if (record.Act4ResetAt >= ServerCalendar.Local.StartOfMonth(now))
        {
            return false;
        }

        var hadHistory = record.MonthlyAct4Points != 0 || record.Act4Points != 0 || record.Act4Kill != 0 || record.Act4Dead != 0;
        var earnedLastMonth = record.Act4ResetAt >= StartOfLastMonth(now) ? record.MonthlyAct4Points : 0;
        record = new Act4RecordComponent(0, 0, 0, now, LastMonthAct4Points: earnedLastMonth);
        return hadHistory;
    }

    public static bool ResetAct4IfDue(this PlayerComponentBundle character, Instant now)
    {
        var cleared = false;
        character.Update((ref Act4RecordComponent record) => cleared = ResetAct4IfDue(ref record, now));
        return cleared;
    }

    // Asked before points are earned or spent as well: until the minute's job runs they would still join last month's.
    public static async Task StartSeasonIfDueAsync(this PlayerComponentBundle character, Instant now)
    {
        if (!character.ResetAct4IfDue(now))
        {
            return;
        }

        await character.SendPacketAsync(character.GenerateScr());
        await character.SendPacketsAsync(
            [I18NPackets.Msgi(MessageType.Default, Game18NConstString.ContributionAndBattleStatsReset),
             character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ContributionAndBattleStatsReset)]);
    }
}
