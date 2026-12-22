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

        // The npctalk.dat text a dialog's shop sign shows where the dialog's own title is not it, mostly because
        // that title has no text.
        public static readonly IReadOnlyDictionary<short, string> DialogTitles = new Dictionary<short, string>
        {
            // Fishing Tackle Shop
            [467] = "zts22810e",
            // Cooking Shop
            [468] = "zts23160e",
            // Family Manager
            [541] = "zts24033e",
            // Rainbow Shop
            [542] = "zts20892e",
            // Arrow Shop
            [543] = "zts24071e",
            // Supermarket
            [545] = "zts24082e",
            // Accessory Shop
            [546] = "zts24091e",
            // Alchemist's Shop
            [547] = "zts24096e",
        };

        public static string KeyOf(short mapId, short vNum) => Keys.GetValueOrDefault((mapId, vNum), string.Empty);
    }
}
