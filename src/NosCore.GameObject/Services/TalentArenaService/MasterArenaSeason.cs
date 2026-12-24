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

namespace NosCore.GameObject.Services.TalentArenaService
{
    // Master points and Arena of Masters entries are cleared when a new month begins.
    public static class MasterArenaSeason
    {
        public static bool IsMasterArenaResetDue(this CharacterDto character, Instant now) =>
            character.MasterArenaResetAt < ServerCalendar.Local.StartOfMonth(now);

        public static bool ResetMasterArenaIfDue(ref ArenaRecordComponent record, Instant now)
        {
            if (record.MasterArenaResetAt >= ServerCalendar.Local.StartOfMonth(now))
            {
                return false;
            }

            record = record with { MasterPoints = 0, MasterTicket = 0, MasterArenaResetAt = now };
            return true;
        }

        public static bool ResetMasterArenaIfDue(this PlayerComponentBundle character, Instant now)
        {
            var reset = false;
            character.Update((ref ArenaRecordComponent record) => reset = ResetMasterArenaIfDue(ref record, now));
            return reset;
        }
    }
}
