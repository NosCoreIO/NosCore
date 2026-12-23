//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The sound an effect-playing item makes, by the effect it plays.
    public static class PlayEffectSounds
    {
        public static readonly IReadOnlyDictionary<int, short> ByEffect = new Dictionary<int, short>
        {
            [859] = 1343,
            [860] = 1344,
            [861] = 1344,
            [875] = 1558,
            [876] = 1559,
            [877] = 1560,
            [878] = 1560,
            [879] = 1561,
            [880] = 1561,
        };
    }
}
