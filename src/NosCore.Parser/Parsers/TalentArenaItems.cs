//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Items whose text limits them to the Arena of Talents; Item.dat has no column for it.
    public static class TalentArenaItems
    {
        public static readonly IReadOnlySet<short> VNums = new HashSet<short>
        {
            2802, 5935, 5936, 5937, 5938, 5939, 5940, 5942, 5943, 5944, 5945, 5946,
        };
    }
}
