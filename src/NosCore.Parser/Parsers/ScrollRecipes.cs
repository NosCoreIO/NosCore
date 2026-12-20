//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Scroll recipes a packet trace showed but packet.txt lacks. A time-space piece turns itself into the
    // hidden stone it belongs to.
    public static class ScrollRecipes
    {
        public static readonly IReadOnlyList<(short ScrollVNum, short ItemVNum, byte Amount, (short VNum, short Amount)[] Materials)> All =
        [
            (1317, 1833, 1, [(1317, 1)]),
        ];
    }
}
