//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The talk npctalk.dat keeps for an NPC, by the speaker or title of the dialog, for the ones a packet trace never
    // shows or shows with no talk.
    public static class NpcDialogs
    {
        // NPCs the traces show with no talk, which the client cannot click.
        private static readonly IReadOnlyDictionary<short, short> Untold = new Dictionary<short, short>
        {
            // Crusader Captain, Cylloan
            [2535] = 517,
        };

        private static readonly IReadOnlyDictionary<short, short> Everywhere = new Dictionary<short, short>
        {
            // Flake the Snow Fairy
            [1435] = 510,
            // Fisherman Wade
            [788] = 467,
            // Raid Token Manager
            [1577] = 570,
            // Chef Terry
            [1946] = 468,
            // Pet Trainer Lucy
            [1947] = 469,
            // Guard of Tart Hapendam
            [2658] = 538,
            // AI Assistant Allos
            [3352] = 566,
            // Ain, on the Peak of Mount Krem
            [3202] = 540,
            // Angry White Witch Laurena
            [2687] = 534,
            // Wandering Alchemist
            [2677] = 3296,
            // Merchant, Desert Eagle City
            [2675] = 3294,
            // Backstreet Alchemist
            [2676] = 3295,
            // Utegarda
            [2622] = 527,
            // Scout
            [2623] = 3149,
            // Felice
            [2575] = 516,
            // Kirel
            [2578] = 521,
            // Astaroth
            [2579] = 520,
            // Airship Captain, Cylloan
            [2583] = 518,
            // Wounded Crusader
            [2597] = 9960,
            // Elias
            [1364] = 450,
            // Eldin
            [1365] = 530,
            // Jennifer
            [2650] = 532,
            // Yertirand
            [2651] = 3220,
            // Goth Elder
            [2652] = 3221,
            // Goth Girl
            [2653] = 3217,
            // Pirate Captain
            [2655] = 3223,
            // Quartermaster, Tart Hapendam
            [2659] = 531,
            // Kerzena
            [2581] = 9982,
            // Eldinen
            [2582] = 9975,
            // Professor Macavity
            [2686] = 533,
            // Captain, Invaded Western Mine Plains
            [3363] = 555,
            // Captured Mullan
            [1545] = 556,
            // Undercity Equipment Crafter
            [1558] = 568,
            // Celestial Spire Catacombs Manager
            [1605] = 574,
            // Tieclo
            [3350] = 565,
            // Undercity Powerplant Manager
            [3354] = 557,
            // Undercity Inventor
            [3355] = 561,
            // Undercity Engineer
            [3356] = 559,
            // Undercity Cook
            [3357] = 560,
            // Undercity Family Manager
            [3358] = 562,
            // Undercity Railway Manager
            [3359] = 563,
            // Undercity Jeweller
            [3360] = 564,
            // Mullang
            [3368] = 558,
            // Undercity NosBazaar Manager
            [3377] = 567,
            // Joseon Dynasty Portal
            [1642] = 585,
            // Troy Portal
            [1643] = 586,
            // Thrudheim Portal
            [1644] = 587,
            // Britain Portal
            [1645] = 588,
            // Unknown Location Portal
            [1646] = 589,
            // Admiral Yi
            [1651] = 576,
            // Achilles
            [1652] = 579,
            // Merlin the Bard
            [1653] = 578,
            // Thor the Thunderer
            [1661] = 577,
            // Commander Ellyk
            [1647] = 580,
            // Celestial Lair Portal
            [1453] = 549,
            // Portal to the Land of Life
            [1464] = 552,
            // Ain
            [3152] = 539,
            // Mayor Caesar
            [3153] = 541,
            // Captain Enrico
            [3154] = 542,
            // Quartermaster Marto
            [3155] = 543,
            // President Alesio
            [3156] = 544,
            // Rancher Emily
            [3157] = 545,
            // Transport Supervisor Pavio
            [3158] = 546,
            // Missing Recruit
            [3159] = 550,
            // Draconian Alchemist
            [3160] = 547,
            // Strange Chest
            [3237] = 548,
            // Wounded Draconian Soldier
            [3239] = 551,
            // Shepherdess Shania
            [3253] = 553,
        };

        private static readonly IReadOnlyDictionary<(short MapId, short VNum), short> OnOneMap = new Dictionary<(short MapId, short VNum), short>
        {
            // Techron, Sunny Meadows
            [(4, 1567)] = 569,
            // Techron, Dimensio's Lab
            [(293, 1567)] = 590,
            // Doctor Dimensio, his lab
            [(293, 1654)] = 575,
            // Doctor Dimensio, Joseon Army Camp
            [(294, 1654)] = 581,
            // Doctor Dimensio, Troy Coast
            [(296, 1654)] = 582,
            // Doctor Dimensio, Thor's Temple
            [(298, 1654)] = 583,
            // Doctor Dimensio, Whispering Forest
            [(301, 1654)] = 584,
            // Doctor Dimensio, Dimension Rift 1
            [(303, 1654)] = 591,
            // Airship Captain, on the way to Ancelloan's Will
            [(2526, 2598)] = 524,
            // Airship Captain, on the way to Cylloan
            [(2527, 2598)] = 525,
        };

        public static short OfTraced(short vNum) => Untold.GetValueOrDefault(vNum);

        public static short Of(short mapId, short vNum) =>
            OnOneMap.TryGetValue((mapId, vNum), out var dialog) ? dialog : Everywhere.GetValueOrDefault(vNum);
    }
}
