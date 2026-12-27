//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The gloves and shoes whose English description says they can only be combined with the same item.
    public static class SameItemCombinations
    {
        public static readonly IReadOnlySet<short> VNums = new HashSet<short>
        {
            4644, 4646, 8653, 8655, 8754, 8755, 8803, 8804, 8805, 8806, 8844, 8845, 8846, 8847, 8875, 8876, 8914, 8915,
        };
    }
}
