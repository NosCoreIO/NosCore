//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Map;

namespace NosCore.Parser.Parsers
{
    public static class MapArenas
    {
        public static readonly IReadOnlyDictionary<short, ArenaType> ByMapId = new Dictionary<short, ArenaType>
        {
            [2006] = ArenaType.Individual,
            [2106] = ArenaType.Family,
        };
    }
}
