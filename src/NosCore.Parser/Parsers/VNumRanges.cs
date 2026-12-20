//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    public static class VNumRanges
    {
        public static Dictionary<short, T> WithRange<T>(this Dictionary<short, T> table, short first, short last, T value) =>
            table.WithRange(first, last, _ => value);

        public static Dictionary<short, T> WithRange<T>(this Dictionary<short, T> table, short first, short last, Func<short, T> value)
        {
            for (var vnum = first; vnum <= last; vnum++)
            {
                table.Add(vnum, value(vnum));
            }

            return table;
        }
    }
}
