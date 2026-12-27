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

    public static bool ResetAct4IfDue(ref Act4RecordComponent record, Instant now)
    {
        if (record.Act4ResetAt >= ServerCalendar.Local.StartOfMonth(now))
        {
            return false;
        }

        var hadHistory = record.MonthlyAct4Points != 0 || record.Act4Points != 0 || record.Act4Kill != 0 || record.Act4Dead != 0;
        record = new Act4RecordComponent { Act4ResetAt = now };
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
