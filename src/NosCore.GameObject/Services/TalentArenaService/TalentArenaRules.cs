//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.TalentArenaService
{
    public static class TalentArenaRules
    {
        public const int MasterPointsPerWin = 1;
        public const int CallsPerTeam = 5;
        public static readonly TimeSpan CallDelay = TimeSpan.FromSeconds(3);
        public static readonly TimeSpan CallLength = TimeSpan.FromSeconds(30);
        public const int CallEffect = 4432;

        public static ArenaTeamType Opponent(ArenaTeamType team) =>
            team == ArenaTeamType.Zenas ? ArenaTeamType.Erenia : ArenaTeamType.Zenas;

        public static bool Won(ArenaTeamType team, ArenaResultType result) =>
            result == (team == ArenaTeamType.Zenas ? ArenaResultType.ZenasWon : ArenaResultType.EreniaWon);

        // Only a win counts in the Arena of Masters, for MasterPointsPerWin points.
        public static int RecordMasters(ref ArenaRecordComponent record, ArenaTeamType team, ArenaResultType result, Instant now)
        {
            MasterArenaSeason.ResetMasterArenaIfDue(ref record, now);
            if (!Won(team, result))
            {
                return 0;
            }

            record.MasterPoints += MasterPointsPerWin;
            return MasterPointsPerWin;
        }

        // A draw counts as neither a win nor a loss.
        public static void Record(ref ArenaRecordComponent record, ArenaTeamType team, ArenaResultType result)
        {
            if (result == ArenaResultType.Draw)
            {
                return;
            }

            if (Won(team, result))
            {
                record.TalentWin++;
            }
            else
            {
                record.TalentLose++;
            }
        }

        public static ArenaResultType? Result(IReadOnlyCollection<(ArenaTeamType Team, bool Defeated)> fighters)
        {
            var zenasLeft = fighters.Any(f => f.Team == ArenaTeamType.Zenas && !f.Defeated);
            var ereniaLeft = fighters.Any(f => f.Team == ArenaTeamType.Erenia && !f.Defeated);
            return (zenasLeft, ereniaLeft) switch
            {
                (true, true) => null,
                (true, false) => ArenaResultType.ZenasWon,
                (false, true) => ArenaResultType.EreniaWon,
                _ => ArenaResultType.Draw,
            };
        }

        // The teammate a fighter in the ring brings in: the calledIndex-th of their teammates in
        // fighting order, while that one is still in the match, on the bench and not already called.
        public static long? CallTarget(IReadOnlyCollection<TalentArenaFighter> fighters, long callerId, byte calledIndex, int callsUsed)
        {
            var caller = fighters.FirstOrDefault(f => f.CharacterId == callerId);
            if (caller is not { InRing: true, Defeated: false } || callsUsed >= CallsPerTeam)
            {
                return null;
            }

            var called = fighters.Where(f => f.Team == caller.Team && f.CharacterId != callerId).OrderBy(f => f.Order)
                .ElementAtOrDefault(calledIndex);
            return called is { Defeated: false, InRing: false, Called: false } ? called.CharacterId : null;
        }
    }
}
