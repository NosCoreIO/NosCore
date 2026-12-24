//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;

namespace NosCore.Parser.Parsers
{
    // Items that leave their BUFF row empty, and the card they grant.
    public static class GrantedCards
    {
        public static readonly IReadOnlyDictionary<ItemEffectType, short> ByEffect = new Dictionary<ItemEffectType, short>
        {
            [ItemEffectType.SpeedBooster] = 336,
            [ItemEffectType.AncelloansBlessing] = 121,
            [ItemEffectType.GuardianAngelsBlessing] = 122,
            // Every client language names this item and card 484 alike.
            [ItemEffectType.EreniasBlessing] = 484,
            [ItemEffectType.HeatResistance] = 340,
            [ItemEffectType.FairyBooster] = 131,
        };

        public static readonly IReadOnlyDictionary<short, short> ByVNum = new Dictionary<short, short>
        {
            [1362] = 146,
            [5195] = 146,
            [5211] = 146,
            [9075] = 146,
            [5370] = 393,
            [9116] = 393,
            [9782] = 1455,
        };

        // Each wing design's effect, as its item description lists it, is the card named after those wings.
        public static readonly IReadOnlyDictionary<int, short> ByWingDesign = new Dictionary<int, short>
        {
            [6] = 387,
            [7] = 395,
            [8] = 396,
            [9] = 397,
            [10] = 398,
            [11] = 410,
            [12] = 411,
            [13] = 444,
        };
    }
}
