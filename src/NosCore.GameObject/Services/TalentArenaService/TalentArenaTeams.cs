//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.Shared.Enumerations;
using System.Linq;

namespace NosCore.GameObject.Services.TalentArenaService
{
    public sealed record TalentArenaEntrant(long CharacterId, byte Level);

    // Teams of three whose levels lie within a gap of each other, then two teams whose average
    // levels lie within the same gap.
    public static class TalentArenaTeams
    {
        public const int TeamSize = 3;

        public static bool CanTeamUp(IReadOnlyCollection<TalentArenaEntrant> team, IReadOnlyCollection<TalentArenaEntrant> other, int maxLevelGap)
        {
            if (team.Count + other.Count > TeamSize)
            {
                return false;
            }

            var levels = team.Concat(other).Select(e => (int)e.Level).ToList();
            return levels.Max() - levels.Min() <= maxLevelGap;
        }

        // What a full team's classes put on each of its fighters: a bonus when all differ, a penalty when all are the same.
        public static CardTrigger CombinationOf(IReadOnlyCollection<CharacterClassType> classes) =>
            classes.Count < TeamSize ? CardTrigger.None : classes.Distinct().Count() switch
            {
                TeamSize => CardTrigger.ArenaTeamOfThreeClasses,
                1 => CardTrigger.ArenaTeamOfOneClass,
                _ => CardTrigger.None,
            };

        public static bool AreRivals(IReadOnlyCollection<TalentArenaEntrant> team, IReadOnlyCollection<TalentArenaEntrant> other, int maxLevelGap) =>
            team.Count == TeamSize && other.Count == TeamSize
            && System.Math.Abs(team.Average(e => e.Level) - other.Average(e => e.Level)) <= maxLevelGap;
    }
}
