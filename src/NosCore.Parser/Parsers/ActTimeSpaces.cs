//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The time-spaces each act chapter counts, keyed by act and chapter: the first id and how many follow it, the last
    // one closing the chapter. Act 1 follows its chapters' level bands; act 3 runs over ids
    // 64-78, split here by act_desc.dat's chapter sizes, which packet traces confirm for chapters 3 to 6.
    // Act 2 runs over 18 time-spaces against 13 in act_desc.dat, so how they split is not known and its chapters are
    // left out, as are acts 6 and later.
    public static class ActTimeSpaces
    {
        public static readonly IReadOnlyDictionary<(byte Act, byte Chapter), (short First, byte Count)> All =
            new Dictionary<(byte, byte), (short, byte)>
            {
                [(1, 1)] = (0, 10),
                [(1, 2)] = (10, 6),
                [(1, 3)] = (16, 8),
                [(1, 4)] = (24, 10),
                [(1, 5)] = (34, 6),
                [(1, 6)] = (40, 6),
                [(3, 1)] = (64, 2),
                [(3, 2)] = (66, 3),
                [(3, 3)] = (69, 2),
                [(3, 4)] = (71, 3),
                [(3, 5)] = (74, 3),
                [(3, 6)] = (77, 2),
                [(4, 1)] = (79, 1),
                [(5, 1)] = (80, 3),
            };
    }
}
