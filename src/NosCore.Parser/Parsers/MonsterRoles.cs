//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Battle;

namespace NosCore.Parser.Parsers
{
    // Monsters the server recognises by what they are for.
    public static class MonsterRoles
    {
        public static readonly IReadOnlyDictionary<short, MonsterRole> ByVNum = new Dictionary<short, MonsterRole>
        {
            [556] = MonsterRole.FactionGuardian,
            [922] = MonsterRole.LargeRainbowCrystal,
            [923] = MonsterRole.MediumRainbowCrystal,
            [924] = MonsterRole.SmallRainbowCrystal,
            [1564] = MonsterRole.GlacernonSeal,
            [2371] = MonsterRole.OnyxDragon,
        };
    }
}
