//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The heroes the synchronisation cards call up carry no effect for their blow in the monster data.
    public static class HeroBlowEffects
    {
        public static readonly IReadOnlyDictionary<short, short> ByVNum = new Dictionary<short, short>
        {
            [2396] = 8581,
            [2397] = 8671,
            [2398] = 8682,
            [2399] = 8701,
        };
    }
}
