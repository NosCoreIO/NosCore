//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The client data has no Instant Combat table; these are the monsters each level bracket faces
    // per wave (wave 4 brings the boss) and what each player receives before the next wave. The 70
    // bracket and the 80 bracket's monsters have been checked against traces; the other prize amounts
    // are unconfirmed. A trace shows the last monster of each wave twice, so counting its in lines gives
    // one too many: the 16 and 14 of the unchecked brackets may be that.
    public static class InstantCombatWaves
    {
        public static readonly IReadOnlyList<(byte LevelMinimum, byte Wave, short NpcMonsterVNum, short Amount, bool IsMoving)> Monsters =
        [
            (1, 0, 1, 16, true),
            (1, 0, 58, 15, true),
            (1, 0, 105, 16, true),
            (1, 0, 107, 15, true),
            (1, 0, 108, 8, true),
            (1, 0, 111, 15, true),
            (1, 0, 136, 15, true),

            (1, 1, 194, 15, true),
            (1, 1, 114, 15, true),
            (1, 1, 99, 15, true),
            (1, 1, 39, 15, true),
            (1, 1, 2, 16, true),

            (1, 2, 140, 15, true),
            (1, 2, 100, 15, true),
            (1, 2, 81, 15, true),
            (1, 2, 12, 15, true),
            (1, 2, 4, 16, true),

            (1, 3, 115, 15, true),
            (1, 3, 112, 15, true),
            (1, 3, 110, 15, true),
            (1, 3, 14, 15, true),
            (1, 3, 5, 16, true),

            (1, 4, 979, 1, true),
            (1, 4, 167, 15, true),
            (1, 4, 137, 10, true),
            (1, 4, 22, 15, false),
            (1, 4, 17, 8, true),
            (1, 4, 16, 16, true),

            (40, 0, 120, 15, true),
            (40, 0, 151, 15, true),
            (40, 0, 149, 15, true),
            (40, 0, 139, 15, true),
            (40, 0, 73, 16, true),

            (40, 1, 152, 15, true),
            (40, 1, 147, 15, true),
            (40, 1, 104, 15, true),
            (40, 1, 62, 15, true),
            (40, 1, 8, 16, true),

            (40, 2, 153, 15, true),
            (40, 2, 132, 15, true),
            (40, 2, 86, 15, true),
            (40, 2, 76, 15, true),
            (40, 2, 68, 16, true),

            (40, 3, 134, 15, true),
            (40, 3, 91, 15, true),
            (40, 3, 133, 15, true),
            (40, 3, 70, 15, true),
            (40, 3, 89, 16, true),

            (40, 4, 154, 15, true),
            (40, 4, 200, 15, true),
            (40, 4, 77, 8, true),
            (40, 4, 217, 15, true),
            (40, 4, 724, 1, true),

            (50, 0, 134, 15, true),
            (50, 0, 91, 15, true),
            (50, 0, 89, 15, true),
            (50, 0, 77, 15, true),
            (50, 0, 71, 16, true),

            (50, 1, 217, 15, true),
            (50, 1, 200, 15, true),
            (50, 1, 154, 15, true),
            (50, 1, 92, 15, true),
            (50, 1, 79, 16, true),

            (50, 2, 235, 15, true),
            (50, 2, 226, 15, true),
            (50, 2, 214, 15, true),
            (50, 2, 204, 15, true),
            (50, 2, 201, 15, true),

            (50, 3, 249, 15, true),
            (50, 3, 236, 15, true),
            (50, 3, 227, 15, true),
            (50, 3, 218, 15, true),
            (50, 3, 202, 15, true),

            (50, 4, 583, 1, true),
            (50, 4, 400, 13, true),
            (50, 4, 255, 8, true),
            (50, 4, 253, 13, true),
            (50, 4, 251, 10, true),
            (50, 4, 205, 14, true),

            (60, 0, 242, 12, true),
            (60, 0, 234, 12, true),
            (60, 0, 215, 12, true),
            (60, 0, 207, 12, true),
            (60, 0, 202, 13, true),

            (60, 1, 402, 12, true),
            (60, 1, 253, 12, true),
            (60, 1, 237, 12, true),
            (60, 1, 216, 12, true),
            (60, 1, 205, 13, true),

            (60, 2, 402, 12, true),
            (60, 2, 243, 12, true),
            (60, 2, 228, 12, true),
            (60, 2, 255, 12, true),
            (60, 2, 205, 13, true),

            (60, 3, 268, 12, true),
            (60, 3, 255, 12, true),
            (60, 3, 254, 12, true),
            (60, 3, 174, 12, true),
            (60, 3, 172, 13, true),

            (60, 4, 725, 1, true),
            (60, 4, 407, 12, true),
            (60, 4, 272, 12, true),
            (60, 4, 261, 12, true),
            (60, 4, 256, 12, true),
            (60, 4, 275, 13, true),

            (70, 0, 402, 15, true),
            (70, 0, 253, 15, true),
            (70, 0, 237, 15, true),
            (70, 0, 216, 15, true),
            (70, 0, 205, 16, true),

            (70, 1, 402, 15, true),
            (70, 1, 243, 15, true),
            (70, 1, 228, 15, true),
            (70, 1, 225, 15, true),
            (70, 1, 205, 16, true),

            (70, 2, 255, 15, true),
            (70, 2, 254, 15, true),
            (70, 2, 251, 15, true),
            (70, 2, 174, 15, true),
            (70, 2, 172, 16, true),

            (70, 3, 407, 15, true),
            (70, 3, 272, 15, true),
            (70, 3, 261, 15, true),
            (70, 3, 257, 15, true),
            (70, 3, 256, 15, true),
            (70, 3, 175, 16, true),

            (70, 4, 748, 1, true),
            (70, 4, 444, 13, true),
            (70, 4, 439, 13, true),
            (70, 4, 275, 13, true),
            (70, 4, 274, 13, true),
            (70, 4, 273, 13, true),
            (70, 4, 163, 14, true),

            (80, 0, 1007, 15, true),
            (80, 0, 1003, 15, false),
            (80, 0, 1002, 15, true),
            (80, 0, 1001, 15, true),
            (80, 0, 1000, 15, true),

            (80, 1, 1199, 15, true),
            (80, 1, 1198, 15, true),
            (80, 1, 1197, 15, true),
            (80, 1, 1196, 15, true),
            (80, 1, 1123, 15, true),

            (80, 2, 1305, 15, true),
            (80, 2, 1304, 15, true),
            (80, 2, 1303, 15, true),
            (80, 2, 1302, 15, true),
            (80, 2, 1194, 15, true),

            (80, 3, 1902, 15, true),
            (80, 3, 1901, 15, true),
            (80, 3, 1900, 15, true),
            (80, 3, 1045, 15, true),
            (80, 3, 1043, 15, true),
            (80, 3, 1042, 15, true),

            (80, 4, 637, 1, true),
            (80, 4, 1903, 13, true),
            (80, 4, 1053, 13, true),
            (80, 4, 1051, 13, true),
            (80, 4, 1049, 13, true),
            (80, 4, 1048, 13, true),
            (80, 4, 1047, 13, true),
        ];

        public static readonly IReadOnlyList<(byte LevelMinimum, byte Wave, short ItemVNum, short Amount, int? Chance)> Drops =
        [
            (1, 0, 2027, 5, null),
            (1, 0, 2018, 5, null),
            (1, 0, 180, 1, null),

            (1, 1, 1002, 3, null),
            (1, 1, 1005, 3, null),
            (1, 1, 181, 1, null),

            (1, 2, 1002, 5, null),
            (1, 2, 1005, 5, null),

            (1, 3, 1003, 5, null),
            (1, 3, 1006, 5, null),

            (40, 0, 1008, 3, null),
            (40, 0, 180, 1, null),

            (40, 1, 1008, 3, null),
            (40, 1, 181, 1, null),

            (40, 2, 1009, 3, null),
            (40, 2, 1246, 1, null),
            (40, 2, 1247, 1, null),

            (40, 3, 1009, 3, null),
            (40, 3, 1248, 1, null),

            (50, 0, 1008, 3, null),
            (50, 0, 180, 1, null),

            (50, 1, 1008, 3, null),
            (50, 1, 181, 1, null),

            (50, 2, 1009, 3, null),
            (50, 2, 1246, 1, null),
            (50, 2, 1247, 1, null),

            (50, 3, 1009, 3, null),
            (50, 3, 1248, 1, null),

            (60, 0, 1010, 4, null),
            (60, 0, 1246, 1, null),

            (60, 1, 1010, 3, null),
            (60, 1, 1247, 1, null),

            (60, 2, 1010, 13, null),
            (60, 2, 1246, 1, null),
            (60, 2, 1247, 1, null),

            (60, 3, 1011, 5, null),
            (60, 3, 1029, 1, null),
            (60, 3, 1248, 1, null),

            (70, 0, 1010, 5, null),
            (70, 0, 1246, 1, null),

            (70, 1, 1010, 5, null),
            (70, 1, 1247, 1, null),

            (70, 2, 1010, 10, null),
            (70, 2, 1246, 1, null),
            (70, 2, 1247, 1, null),

            (70, 3, 1011, 10, null),
            (70, 3, 1029, 1, null),
            (70, 3, 1248, 3, null),

            (80, 0, 1011, 10, null),
            (80, 0, 1246, 3, null),

            (80, 1, 1011, 10, null),
            (80, 1, 1247, 3, null),

            (80, 2, 1011, 10, null),
            (80, 2, 1246, 3, null),
            (80, 2, 1248, 3, null),

            (80, 3, 1011, 10, null),
            (80, 3, 1030, 5, null),
            (80, 3, 2282, 20, null),

            // Two reward boxes now and then come on top: 7 and 11 of 318 recorded prizes, of any of the four waves.
            (80, 0, 5722, 1, 2_200),
            (80, 0, 5723, 1, 3_500),
            (80, 1, 5722, 1, 2_200),
            (80, 1, 5723, 1, 3_500),
            (80, 2, 5722, 1, 2_200),
            (80, 2, 5723, 1, 3_500),
            (80, 3, 5722, 1, 2_200),
            (80, 3, 5723, 1, 3_500),
        ];

        // The damage each wave's prize needs, measured across 100 runs of the 80 bracket: a player below it is refused,
        // one at or above it gets the prize. About 1% of those runs land on the wrong side, so each value is only good
        // to a few thousand. A bracket with no row here gives the prize to anyone who hurt a monster of the wave.
        public static readonly IReadOnlyList<(byte LevelMinimum, byte Wave, int RequiredDamage, long Gold)> PrizeRequirements =
        [
            (80, 0, 25_000, 20_000),
            (80, 1, 67_000, 30_000),
            (80, 2, 110_000, 40_000),
            (80, 3, 165_000, 50_000),
        ];
    }
}
