//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Shops whose dialog title has no text in any client language, by the map and NPC they stand on. The
    // shop packets name them after a quest title, so they take that text; any other shop is named by its dialog.
    public static class ShopNames
    {
        private static readonly IReadOnlyDictionary<(short MapId, short VNum), string> Keys = new Dictionary<(short MapId, short VNum), string>
        {
            [(189, 2033)] = "zts1782e",
            [(145, 2358)] = "zts1913e",
        };

        public static string KeyOf(short mapId, short vNum) => Keys.GetValueOrDefault((mapId, vNum), string.Empty);
    }
}
