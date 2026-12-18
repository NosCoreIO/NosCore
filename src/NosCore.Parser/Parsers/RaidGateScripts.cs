//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The instance script each raid gate runs, by the map and cell the gate stands on. A gate listed here exists
    // even when the packet trace never shows it.
    public static class RaidGateScripts
    {
        public static readonly IReadOnlyDictionary<(short MapId, short X, short Y), string> All =
            new Dictionary<(short MapId, short X, short Y), string>
            {
                [(232, 103, 125)] = "raid-zenas",
                [(236, 130, 117)] = "raid-erenia",
                [(2500, 24, 3)] = "raid-castra",
                [(2510, 20, 5)] = "raid-mother-cuby",
                [(2515, 19, 3)] = "raid-witch-laurena",
                [(2520, 25, 1)] = "raid-ginseng",
                [(2530, 24, 10)] = "raid-spider",
                [(2536, 26, 25)] = "raid-grenigas",
                [(2550, 19, 3)] = "raid-chicken-king",
                [(2590, 15, 43)] = "raid-robber-gang",
                [(2587, 12, 43)] = "raid-glacerus",
            };
    }
}
