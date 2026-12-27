//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The place at the heart of each town the free trips lead to. A trip lands on any cell around it, so one
    // recorded landing only says which town it is.
    public static class TownPlaces
    {
        public static readonly IReadOnlyDictionary<short, (short X, short Y)> All = new Dictionary<short, (short X, short Y)>
        {
            [1] = (80, 116),
            [20] = (9, 92),
            [145] = (13, 110),
            // Its landings span one row more than the others', so the row may be 62.
            [170] = (88, 61),
            [177] = (150, 73),
            [189] = (56, 166),
        };
    }
}
