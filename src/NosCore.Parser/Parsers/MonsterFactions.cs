//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // The Angel and Demon Guardians standing on the Act 4 maps.
    public static class MonsterFactions
    {
        public static readonly IReadOnlyDictionary<short, FactionType> ByVNum = new Dictionary<short, FactionType>
        {
            [679] = FactionType.Angel,
            [680] = FactionType.Demon,
        };
    }
}
