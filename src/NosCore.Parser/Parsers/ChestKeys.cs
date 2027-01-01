//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // PETINFO[3] of these chests says that they need an item, but no column names it. The Robber Gang Chest takes the
    // Robber Gang Key and the Treasure Chest of Oblivion takes Ibrahim's Golden Key.
    public static class ChestKeys
    {
        public static readonly IReadOnlyDictionary<short, short> ByMonster = new Dictionary<short, short>
        {
            [1346] = 1875,
            [1347] = 1876,
        };
    }
}
