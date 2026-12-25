//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Amulets whose INDEX row names no effect, though the packet traces show one replayed on the wearer: the
    // Swordsman's here, then the Archer's and the Magician's.
    public static class AmuletEffects
    {
        public static readonly IReadOnlyDictionary<short, short> ByVNum = new Dictionary<short, short>
        {
            [4503] = 4544,
            [4504] = 4294,
        };
    }
}
