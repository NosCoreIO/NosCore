//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The monsters each costume scroll can turn its user into, by monster.dat vnum. The Halloween
    // lists come from the scrolls' English descriptions; monster.dat has no Whitewitch, so the Strong
    // Whitewitch stands in. The Ice Costume Scroll's text only says "a Glacernon monster": its list is
    // Glacernon's own monsters, of which packet traces show players as Kangpen and Ice Witch.
    public static class CostumeScrolls
    {
        private static readonly short[] BookOfHalloween =
        [
            446, // Yak Warrior
            324, // Princess Catrisha
            404, // Pinching Torturer
            405, // Wheel Torturer
            406, // Iron Torturer
        ];

        private static readonly short[] Halloween =
        [
            .. BookOfHalloween,
            441, // Death Warrior
            276, // Dust King
            248, // Darkwitch
            249, // Bloodwitch
            438, // Strong Whitewitch
        ];

        private static readonly short[] Ice =
        [
            520, // Enkidu
            543, // Cappen
            544, // Kangpen
            545, // Jackpen
            547, // Gnoll Warrior
            549, // Giant Yeti
            552, // Ice Witch
            668, // Fierce Prota
            754, // Snow Lion
        ];

        public static readonly IReadOnlyDictionary<short, short[]> All = new Dictionary<short, short[]>
        {
            [1913] = Halloween, // Halloween Costume Scroll
            [1914] = BookOfHalloween, // Book of Halloween Transformation
            [1915] = Halloween, // Halloween Costume Scroll (Event)
            [1947] = Ice, // Ice Costume Scroll
            [1948] = Ice, // Ice Costume Scroll (Event)
        };
    }
}
