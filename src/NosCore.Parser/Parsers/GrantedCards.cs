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
            [5] = 4002,
            [6] = 387,
            [7] = 395,
            [8] = 396,
            [9] = 397,
            [10] = 398,
            [11] = 410,
            [12] = 411,
            [13] = 444,
            [14] = 663,
            [15] = 686,
            [16] = 755,
            [17] = 838,
            [18] = 851,
            [19] = 926,
            [20] = 985,
            [21] = 1444,
            [22] = 1444,
            [23] = 1444,
            [24] = 1444,
            [25] = 1444,
            [26] = 1444,
            [27] = 1444,
            [28] = 4062,
            [29] = 4121,
            [30] = 4183,
            [31] = 4183,
            [32] = 4183,
            [33] = 4183,
            [34] = 4183,
            [35] = 4183,
            [36] = 4183,
            [37] = 4234,
            [38] = 4252,
            [39] = 4252,
            [40] = 4252,
            [41] = 4252,
            [42] = 4252,
            [43] = 4252,
            [44] = 4252,
            [45] = 4252,
            [46] = 4277,
            [47] = 4278,
            [48] = 4333,
            [49] = 4333,
            [50] = 4333,
            [51] = 4333,
            [52] = 4333,
            [53] = 4333,
            [54] = 4333,
            [55] = 4333,
            [56] = 4433,
            [57] = 4445,
        };
    }
}
