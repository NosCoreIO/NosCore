//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The ways between the Act 8 to 10 maps, which no packet trace visits, on the cells where the minimap
    // draws them. A wide gate has several cells on one side.
    public static class MinimapPortals
    {
        public static readonly IReadOnlyList<(short MapId, (short X, short Y)[] Cells, short OtherMapId, (short X, short Y)[] OtherCells)> Ways =
        [
            // Invaded Western Mine Plains - Invaded Western Mine 1
            (265, [(10, 208)], 266, [(9, 1)]),
            // Invaded Western Mine Plains - Invaded Western Mine 2
            (265, [(19, 7)], 281, [(74, 27)]),
            // Invaded Western Mine 1 - Underground Battlefield
            (266, [(7, 81)], 267, [(77, 1)]),
            // Underground Battlefield - Supply Route
            (267, [(77, 90)], 268, [(47, 1)]),
            // Supply Route - Undercity
            (268, [(47, 94)], 280, [(88, 11)]),
            // Western Basement Path - Upper Laboratory Level
            (269, [(3, 4), (3, 21), (3, 38)], 271, [(101, 17)]),
            // Western Basement Path - Undercity
            (269, [(72, 4), (72, 22), (72, 39)], 280, [(11, 88)]),
            // Lower Laboratory Level - Upper Laboratory Level
            (270, [(51, 2)], 271, [(65, 100)]),
            // Upper Laboratory Level - Secret Lab
            (271, [(4, 2)], 272, [(57, 115)]),
            // Secret Lab - To the secret hut
            (272, [(57, 2)], 283, [(16, 41)]),
            // Eastern Basement Path - Power Plant 1
            (273, [(72, 4), (72, 22), (72, 39)], 274, [(1, 65)]),
            // Eastern Basement Path - Undercity
            (273, [(3, 4), (3, 21), (3, 38)], 280, [(163, 88)]),
            // Power Plant 1 - Power Plant 2
            (274, [(154, 61)], 275, [(1, 45)]),
            // Southern Basement Path - Polluted Area 1
            (276, [(23, 133)], 277, [(16, 2)]),
            // Southern Basement Path - Undercity
            (276, [(80, 2)], 280, [(88, 164)]),
            // Polluted Area 1 - Polluted Area 2
            (277, [(144, 102)], 278, [(137, 3)]),
            // Polluted Area 2 - To the pol. water
            (278, [(48, 117), (67, 117)], 282, [(14, 5)]),
            // Joseon Army Camp - Maple Canyon
            (294, [(156, 66)], 295, [(1, 78)]),
            // Troy Coast - Fortress Route
            (296, [(40, 2)], 297, [(51, 180)]),
            // Thor's Temple - Hoar Forest
            (298, [(226, 164)], 300, [(7, 17)]),
            // Whispering Forest - Avalon
            (301, [(253, 85), (253, 138)], 302, [(1, 91)]),
            // Dimension Rift 1 - Dimension Rift 2
            (303, [(44, 162)], 304, [(14, 11)]),
            // Dimension Rift 2 - Dimension Rift 3
            (304, [(109, 153)], 305, [(21, 6)]),
            // Dimension Rift 3 - Dimension Rift 4
            (305, [(88, 145)], 306, [(49, 6)]),
            // Dimension Rift 4 - Nezarun's Fortress
            (306, [(26, 163)], 307, [(48, 0)]),
            // Dragonveil - Eastern Skytrail
            (2700, [(144, 36)], 2701, [(9, 62)]),
            // Dragonveil - Northern Skytrail
            (2700, [(62, 5)], 2704, [(32, 142)]),
            // Dragonveil - Gorge Path 1
            (2700, [(5, 96)], 2707, [(33, 117)]),
            // Eastern Skytrail - Lakeside Gorge
            (2701, [(148, 59)], 2702, [(27, 21)]),
            // Lakeside Gorge - Dragon Ranch
            (2702, [(150, 26)], 2703, [(3, 114)]),
            // Northern Skytrail - Frozen Lake
            (2704, [(116, 20)], 2705, [(24, 118)]),
            // Frozen Lake - Ice Dungeon
            (2705, [(172, 11)], 2706, [(162, 126)]),
            // Gorge Path 1 - Gorge Path 2
            (2707, [(69, 4)], 2708, [(68, 111)]),
            // Gorge Path 2 - Gorge Path 3
            (2708, [(53, 5)], 2709, [(72, 116)]),
            // Gorge Path 3 - Gravel Gorge
            (2709, [(27, 3)], 2710, [(22, 176)]),
            // Gravel Gorge - Path of Destiny
            (2710, [(70, 177)], 2711, [(116, 21)]),
            // Gravel Gorge - Dragon's Lair
            (2710, [(25, 18)], 2713, [(59, 197)]),
            // Path of Destiny - A. Dragon's Lair
            (2711, [(23, 142)], 2712, [(22, 122)]),
            // A. Dragon's Lair - A. Dragon's Nest
            (2712, [(80, 5)], 2715, [(69, 125)]),
        ];
    }
}
