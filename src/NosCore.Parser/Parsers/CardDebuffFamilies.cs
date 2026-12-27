//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // A family has a card group for the monsters' skills and another for the weapon shells; the last four have one
    // group each.
    public static class CardDebuffFamilies
    {
        public static readonly IReadOnlyDictionary<short, DebuffFamily> ByGroupId = new Dictionary<short, DebuffFamily>
        {
            [0] = DebuffFamily.Bleeding,
            [122] = DebuffFamily.Bleeding,
            [4] = DebuffFamily.Blackout,
            [124] = DebuffFamily.Blackout,
            [125] = DebuffFamily.Freeze,
            [46] = DebuffFamily.HandOfDeath,
            [28] = DebuffFamily.Blind,
            [51] = DebuffFamily.Shock,
        };
    }
}
