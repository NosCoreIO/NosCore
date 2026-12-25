//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The champion level each card asks for; Item.dat has no column for it.
    public static class ChampionExperienceCardLevels
    {
        public static readonly IReadOnlyDictionary<short, byte> ByVNum = new Dictionary<short, byte>
        {
            [13886] = 60,
            [13887] = 70,
            [13888] = 80,
            [13889] = 90,
        };
    }
}
