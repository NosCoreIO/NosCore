//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Specialist cards lent for a single time-space, by the time-space they transform in. Item.dat
    // tells them from the permanent cards only by name; a packet trace shows the lent card refused
    // outside the time-space and the transformation ended on leaving it. Nothing hands these cards out
    // yet: no capture shows which step of the quest line lends them.
    public static class TimeSpaceSpecialists
    {
        private const short DestroyGlacerusIceSeal = 670;

        public static readonly IReadOnlyDictionary<short, short> ByVNum = new Dictionary<short, short>
        {
            [4494] = DestroyGlacerusIceSeal,
            [4495] = DestroyGlacerusIceSeal,
            [4496] = DestroyGlacerusIceSeal,
        };
    }
}
