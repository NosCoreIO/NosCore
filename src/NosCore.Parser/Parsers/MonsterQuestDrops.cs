//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;

namespace NosCore.Parser.Parsers
{
    // Quest items their monster carries although its ITEM row does not list them.
    public static class MonsterQuestDrops
    {
        private const short CrazedCrusader = 2566;
        private const short BrainwashedCrusader = 2567;
        private const short PrayerNote = 5864;
        private const short RosaryBeads = 5865;

        // Not measured: the rate of the diaries the same maps drop.
        private const int Chance = 4500;

        public static IEnumerable<DropDto> All =>
            from monster in new[] { CrazedCrusader, BrainwashedCrusader }
            from item in new[] { PrayerNote, RosaryBeads }
            select new DropDto { VNum = item, Amount = 1, MonsterVNum = monster, DropChance = Chance };
    }
}
