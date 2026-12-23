//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Shared.Enumerations;

namespace NosCore.Parser.Parsers
{
    // The card each weapon shell option can put on what the weapon hits.
    public static class WeaponShellCards
    {
        public static readonly IReadOnlyDictionary<short, WeaponShellOptionType> ByCardId = new Dictionary<short, WeaponShellOptionType>
        {
            [189] = WeaponShellOptionType.MinorBleeding,
            [190] = WeaponShellOptionType.Bleeding,
            [191] = WeaponShellOptionType.HeavyBleeding,
            [196] = WeaponShellOptionType.Blackout,
            [197] = WeaponShellOptionType.DeadlyBlackout,
            [200] = WeaponShellOptionType.Freeze,
        };
    }
}
