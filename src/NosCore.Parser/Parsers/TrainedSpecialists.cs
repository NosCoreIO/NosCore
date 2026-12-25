//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // No data file says how the cards lent for time-space 670 come trained. A packet trace shows the
    // swordsman's with every point spent before its first fight; the archer's and the mage's were never
    // traced, so their points are left for the player to spend.
    public static class TrainedSpecialists
    {
        public static readonly IReadOnlyList<TrainedSpecialistDto> All =
        [
            new() { ItemVNum = 4494, SpLevel = 80, Upgrade = 10, SlDamage = 152, SlElement = 70, SlHp = 38 },
            new() { ItemVNum = 4495, SpLevel = 80, Upgrade = 10 },
            new() { ItemVNum = 4496, SpLevel = 80, Upgrade = 10 },
        ];
    }
}
