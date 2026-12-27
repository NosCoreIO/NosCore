//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Items whose text says a bet with them gives champion gear random shell options; Item.dat has no column for it.
    public static class ShellOptionRollers
    {
        public static readonly IReadOnlySet<short> VNums = new HashSet<short>
        {
            4261, 4262, 8543, 13789, 13802,
        };
    }
}
