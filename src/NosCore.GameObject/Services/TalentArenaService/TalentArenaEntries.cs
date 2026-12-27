//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.Time;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Services.TalentArenaService
{
    public static class TalentArenaEntries
    {
        public const int PerDay = 5;

        public static void RefillTalentEntriesIfDue(this PlayerComponentBundle character, Instant now)
        {
            var today = ServerCalendar.Local.StartOfDay(now);
            character.Update((ref ArenaRecordComponent record) =>
            {
                if (record.TalentEntriesResetAt < today)
                {
                    record = record with { TalentEntriesLeft = PerDay, TalentEntriesResetAt = now };
                }
            });
        }
    }
}
