//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Cards whose TIME row is empty, with their duration in tenths of a second.
    public static class CardDurations
    {
        public static readonly IReadOnlyDictionary<short, int> ByCardId = new Dictionary<short, int>
        {
            [340] = 12000,
        };
    }
}
