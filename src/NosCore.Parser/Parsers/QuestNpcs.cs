//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // NPCs no packet trace shows, on the cell quest.dat sends the player to for a talk with them. Their dialog
    // is the one npctalk.dat keeps for them; which way they face is not known.
    public static class QuestNpcs
    {
        // Above the ids a trace gives the NPCs of a map.
        private const int FirstMapNpcId = 100001;

        // NPCs the traces show with no talk, which the client cannot click, though npctalk.dat keeps one for them.
        public static readonly IReadOnlyDictionary<short, short> MissingDialogs = new Dictionary<short, short>
        {
            // Crusader Captain, Cylloan
            [2535] = 517,
        };

        public static readonly IReadOnlyList<(int MapNpcId, short MapId, short VNum, short X, short Y, short Dialog)> All =
        [
            // Flake the Snow Fairy, NosVille
            (FirstMapNpcId + 0, 1, 1435, 41, 113, 510),
            // Wounded Crusader, Cylloan
            (FirstMapNpcId + 1, 228, 2597, 24, 116, 9960),
            // Captain, Invaded Western Mine Plains
            (FirstMapNpcId + 2, 265, 3363, 174, 186, 555),
            // Captured Mullan, Invaded Western Mine Plains
            (FirstMapNpcId + 3, 265, 1545, 179, 178, 556),
            // AI Assistant Allos, Power Plant 2
            (FirstMapNpcId + 4, 275, 3352, 19, 81, 566),
            // Undercity Powerplant Manager, Undercity
            (FirstMapNpcId + 5, 280, 3354, 104, 68, 557),
            // Undercity Railway Manager, Undercity
            (FirstMapNpcId + 6, 280, 3359, 74, 18, 563),
            // Admiral Yi, Joseon Army Camp
            (FirstMapNpcId + 7, 294, 1651, 63, 35, 576),
            // Doctor Dimensio, Joseon Army Camp
            (FirstMapNpcId + 8, 294, 1654, 66, 36, 581),
            // Achilles, Troy Coast
            (FirstMapNpcId + 9, 296, 1652, 39, 95, 579),
            // Thor the Thunderer, Thor's Temple
            (FirstMapNpcId + 10, 298, 1661, 105, 100, 577),
            // Doctor Dimensio, Dimension Rift 1
            (FirstMapNpcId + 11, 303, 1654, 14, 35, 591),
            // Commander Ellyk, Dimension Rift 1
            (FirstMapNpcId + 12, 303, 1647, 14, 40, 580),
            // Captain Enrico, Dragonveil
            (FirstMapNpcId + 13, 2700, 3154, 45, 11, 542),
            // Mayor Caesar, Dragonveil
            (FirstMapNpcId + 14, 2700, 3153, 78, 15, 541),
            // President Alesio, Dragonveil
            (FirstMapNpcId + 15, 2700, 3156, 93, 16, 544),
            // Ain, Dragonveil
            (FirstMapNpcId + 16, 2700, 3152, 48, 38, 539),
            // Transport Supervisor Pavio, Dragonveil
            (FirstMapNpcId + 17, 2700, 3158, 11, 47, 546),
            // Quartermaster Marto, Dragonveil
            (FirstMapNpcId + 18, 2700, 3155, 11, 50, 543),
            // Rancher Emily, Dragonveil
            (FirstMapNpcId + 19, 2700, 3157, 106, 67, 545),
            // Shepherdess Shania, Dragonveil
            (FirstMapNpcId + 20, 2700, 3253, 106, 80, 553),
        ];
    }
}
