//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Recipe materials that no one holds: the production window takes any shell of these rarities in their place.
    public static class AnyShellMaterials
    {
        public static readonly IReadOnlyDictionary<short, (byte Minimum, byte Maximum)> All = new Dictionary<short, (byte, byte)>
        {
            [8760] = (1, 3),
            [8761] = (4, 5),
            [8762] = (6, 6),
            [8763] = (7, 7),
        };
    }
}
