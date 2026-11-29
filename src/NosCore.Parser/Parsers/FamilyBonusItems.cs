//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Family;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NosCore.Parser.Parsers
{
    // A family quest prize item grants a family bonus when its DATA line names a bonus line and a level:
    // the items sold by the Family Manager carry a family level in the first column instead, and the
    // "- Available" items and the timed boosts leave the line at 0.
    public static class FamilyBonusItems
    {
        public static IReadOnlyDictionary<short, (FamilyBonus Bonus, byte Level)> Read(string itemDat)
        {
            var bonuses = new Dictionary<short, (FamilyBonus, byte)>();
            if (!File.Exists(itemDat))
            {
                return bonuses;
            }

            short? vnum = null;
            foreach (var line in File.ReadLines(itemDat, Encoding.Default))
            {
                var columns = line.Split('\t', StringSplitOptions.TrimEntries);
                switch (columns)
                {
                    case [_, "VNUM", var id, ..]:
                        vnum = short.TryParse(id, out var parsed) ? parsed : null;
                        break;
                    case [_, "DATA", "0", _, var bonusLine, var level, ..] when vnum is { } item
                        && byte.TryParse(bonusLine, out var bonus) && Enum.IsDefined((FamilyBonus)bonus)
                        && byte.TryParse(level, out var bonusLevel):
                        bonuses[item] = ((FamilyBonus)bonus, bonusLevel);
                        break;
                }
            }

            return bonuses;
        }
    }
}
