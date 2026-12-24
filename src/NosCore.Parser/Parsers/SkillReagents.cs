//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Items a cast needs that only the item's own text tells, by skill.
    public static class SkillReagents
    {
        private const short Bait = 2614;
        private const short Lure = 2672;

        public static readonly IReadOnlyDictionary<short, short> BySkillVNum = new Dictionary<short, short>
        {
            // Cast Line, Cast Line (Pro)
            [797] = Bait,
            [1009] = Bait,
            // Advanced Tame
            [1791] = Lure,
        };
    }
}
