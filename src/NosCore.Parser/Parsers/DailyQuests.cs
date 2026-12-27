//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;

namespace NosCore.Parser.Parsers
{
    // The quests whose English title ends in "(Daily)": quest.dat has no column for it. Some titles leave it out:
    // Santa Claus's Request (2210-2235), whose dialog asks for that help once a day, the quests under the "Daily Quest"
    // line of Astaroth (7533), of Erdimien and Utegarda (7542-7546) and of the Act 8 town (7690-7708), and the last step of The Magic Divine Crystal (7635).
    public static class DailyQuests
    {
        private static readonly (short First, short Last)[] Ranges =
        [
            (2210, 2235), (2250, 2255), (5514, 5519), (5898, 5921), (5932, 5953), (7500, 7540), (7542, 7546),
            (7600, 7648), (7652, 7654), (7658, 7660), (7664, 7733),
        ];

        public static bool Contains(short questId) => Ranges.Any(r => questId >= r.First && questId <= r.Last);
    }
}
