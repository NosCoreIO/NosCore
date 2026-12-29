//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Items;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The shops packet.txt leaves out or never opens, by the npctalk.dat dialog of their NPC. The shop type picks
    // the tabs in shoptype.dat, and a tab is the number the client asks for its items with. A shop listed without
    // items only makes things or offers a service.
    public static class NpcShops
    {
        private const byte FamilyShop = 48;
        private const byte FamilyMenu = 5;

        public static readonly IReadOnlyDictionary<short, (byte ShopType, byte Tab, short[] ItemVNums)> All = new Dictionary<short, (byte ShopType, byte Tab, short[] ItemVNums)>
        {
            // Elias
            [450] = (36, 12, [2082, 2083]),
            // Eldin
            [451] = (37, 0, [2071, 2072, 2089, 2156, 2170, 2329, 2384]),
            // Fisherman Wade
            [467] = (94, 0, [2614, 2615]),
            // Chef Terry
            [468] = (95, 0, [2573, 2574, 2575, 2576, 2619]),
            // Pet Trainer Lucy
            [469] = (108, 0, []),
            // Eldin, Tart Hapendam
            [530] = (37, 0, [2071, 2072, 2089, 2156, 2170, 2329, 2384]),
            // Quartermaster, Tart Hapendam
            [531] = (80, 0, []),
            // Ain
            [539] = (101, 0, []),
            // Mayor Caesar
            [541] = (FamilyShop, 0, []),
            // Captain Enrico
            [542] = (82, 0, []),
            // Quartermaster Marto
            [543] = (103, 0, [2082, 2083]),
            // Rancher Emily
            [545] = (106, 0, [1375, 1376, 2028, 2077, 2078, 2079, 2088, 2123, 2294, 2295]),
            // Transport Supervisor Pavio
            [546] = (104, 0, [2050, 2051, 2052, 2053, 2054, 2055, 2056, 2057, 2058, 4649, 4652, 4656]),
            // Draconian Alchemist
            [547] = (105, 0, [1036, 1037, 1038, 1072, 2029, 2030, 2070, 2071, 2072, 2085, 2087, 2089, 2097, 2098, 2102, 2156, 2170, 2329]),
            // Undercity Engineer
            [559] = (110, 0, []),
            // Undercity Cook
            [560] = (112, 0, [1375, 1376, 2028, 2077, 2078, 2079, 2088, 2123, 2294, 2295, 2663]),
            // Undercity Inventor
            [561] = (111, 0, [331, 347, 1036, 1037, 1038, 1072, 1176, 1191, 1192, 1193, 1194, 2029, 2030, 2070, 2071, 2072, 2085, 2086, 2087, 2089, 2097, 2098, 2102, 2130, 2155, 2156, 2170, 2188, 2329, 2610, 2664, 2665]),
            // Undercity Family Manager
            [562] = (FamilyShop, 0, []),
            // Undercity Jeweller
            [564] = (109, 0, [2050, 2051, 2052, 2053, 2054, 2055, 2056, 2057, 2058, 8657, 8658, 8662, 8663, 8667, 8668]),
            // Undercity Equipment Crafter
            [568] = (115, 0, []),
            // Raid Token Manager
            [570] = (116, 0, []),
            // Shell Master
            [571] = (117, 0, []),
            // Celestial Spire Catacombs Manager
            [574] = (122, 0, []),
            // Doctor Dimensio
            [575] = (123, 0, []),
            // Techron
            [590] = (124, 0, []),
            // Priest of Supply
            [9769] = (73, 14, [1585, 2078, 2079, 2082, 2083, 2433, 2457, 5871]),
            // Propga
            [11007] = (91, 0, [2614, 2615]),
            // Propga, Port Moritius
            [11010] = (94, 0, [2614, 2615]),
        };

        public static byte MenuTypeOf(byte shopType) => shopType == FamilyShop ? FamilyMenu : (byte)0;

        // An item page gives the price percentage in ShopKind. Teoman Topp's tabs can be recovered from the item types.
        public static byte TabWithoutRequest(short? npcVNum, byte shopType, ItemType itemType) =>
            (npcVNum, shopType, itemType) switch
            {
                (301, 3, ItemType.Weapon) => 10,
                (301, 3, ItemType.Armor) => 11,
                (301, 3, ItemType.Fashion or ItemType.Ammo or ItemType.Production) => 12,
                _ => 0
            };
    }
}
