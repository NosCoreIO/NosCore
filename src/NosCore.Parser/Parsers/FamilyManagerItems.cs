//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace NosCore.Parser.Parsers
{
    // A family extension the Family Manager sells keeps the family level it needs in DATA[2], the extension
    // before it in DATA[3], its line in DATA[4] and its place in that line in DATA[5]; it has no use effect.
    // Only the rows of a line point at each other; a line with a single extension has nothing to point at
    // and is not recognised.
    public static class FamilyManagerItems
    {
        public static IReadOnlySet<short> Read(string itemDat)
        {
            if (!File.Exists(itemDat))
            {
                return new HashSet<short>();
            }

            var rows = new Dictionary<short, (short Previous, string Line, int Place)>();
            short? vnum = null;
            foreach (var line in File.ReadLines(itemDat, Encoding.Default))
            {
                var columns = line.Split('\t', StringSplitOptions.TrimEntries);
                switch (columns)
                {
                    case [_, "VNUM", var id, ..]:
                        vnum = short.TryParse(id, out var parsed) ? parsed : null;
                        break;
                    case [_, "INDEX", var pocket, var category, ..] when !IsSpecial(pocket, category):
                        vnum = null;
                        break;
                    case [_, "DATA", _, var previous, var upgradeLine, var place, ..] when vnum is { } item
                        && short.TryParse(previous, out var previousItem) && int.TryParse(place, out var placeInLine):
                        rows[item] = (previousItem, upgradeLine, placeInLine);
                        break;
                }
            }

            return rows
                .Where(s => s.Value.Previous > 0 && rows.TryGetValue(s.Value.Previous, out var previous)
                    && previous.Line == s.Value.Line && previous.Place == s.Value.Place - 1)
                .SelectMany(s => new[] { s.Key, s.Value.Previous })
                .ToHashSet();
        }

        private static bool IsSpecial(string pocket, string category) => pocket is "1" or "9" && category == "4";
    }
}
