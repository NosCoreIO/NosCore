//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Shops whose dialog title has no text in any client language. The shop packets name them after a
    // quest title, so they take that text; any other shop is named by its dialog.
    public static class ShopNames
    {
        private static readonly IReadOnlyDictionary<int, string> Keys = new Dictionary<int, string>
        {
            [10541] = "zts1782e",
            [8968] = "zts1913e",
        };

        public static string? KeyOf(int mapNpcId) => Keys.GetValueOrDefault(mapNpcId);
    }
}
