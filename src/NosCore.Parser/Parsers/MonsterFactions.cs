//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // Whoever stands on the Act 4 maps for one of the two sides: the guardians, the ice attacks and the commanders.
    public static class MonsterFactions
    {
        public static readonly IReadOnlyDictionary<short, FactionType> ByVNum = new Dictionary<short, FactionType>
        {
            [679] = FactionType.Angel,
            [680] = FactionType.Demon,
            [972] = FactionType.Angel,
            [973] = FactionType.Demon,
            [2576] = FactionType.Angel,
            [2577] = FactionType.Demon,
        };
    }
}
