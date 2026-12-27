//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // Items whose DATA row leaves their EffectValue out, or gives one NosCore reads differently.
    public static class ItemEffectValues
    {
        // Points a specialist recharger restores, by the tier its DATA row gives.
        public static readonly IReadOnlyDictionary<int, int> SpRechargerPoints = new Dictionary<int, int>
        {
            [1] = 30000,
            [2] = 70000,
            [3] = 180000,
        };

        public const int SpecialistMedalPoints = 30_000;

        // Only the skins' descriptions give it; every one of them says the same.
        public const byte PartnerSkinSpeed = 2;

        public static readonly IReadOnlyDictionary<short, int> ByVNum = new Dictionary<short, int>
            {
                [5838] = 10,
                [9118] = 10,
                [5130] = 10,
                [9072] = 10,
                [5856] = 1,
                [9113] = 1,
                [5839] = 30,
                [9119] = 30,
                [13756] = 30,
                [9031] = 5108,
                [1332] = 5108,
                [9032] = 5109,
                [1333] = 5109,
                [1334] = 5111,
                [9035] = 5106,
                [9036] = 5110,
                [1337] = 5110,
                [9038] = 5114,
                [1339] = 5114,
                [9033] = 5111,
                [9034] = 5107,
                [1335] = 5107,
                [1336] = 5106,
                [5119] = 885,
                [9071] = 885,
                [4340] = 885,
                [4341] = 885,
                [4342] = 885,
                [8306] = 885,
                [8307] = 885,
                [8308] = 885,
                [5916] = 7200,
                [5927] = 7200,
                [5928] = 600,
                [5929] = 600,
                [5930] = 600,
                [13869] = 1_000_000,
                [13593] = 1_000,
                [13594] = 150,
                [13881] = 10_000,
                [13882] = 25_000,
                [13883] = 50_000,
                [13886] = 10_000_000,
                [13887] = 25_000_000,
                [13888] = 50_000_000,
                [13889] = 100_000_000,
                [1581] = 860,
                [1582] = 861,
                [1585] = 859,
                [9044] = 859,
                [9059] = 875,
                [1983] = 875,
                [9060] = 876,
                [1984] = 876,
                [9061] = 877,
                [1985] = 877,
                [9062] = 878,
                [1986] = 878,
                [9063] = 879,
                [1987] = 879,
                [1988] = 880,
                [9064] = 880,
                [4503] = 4544,
                [5904] = 100,
                [4504] = 4294,
                [4194] = 3,
                [1248] = 3,
                [9022] = 3,
                [287] = 1,
                [1246] = 1,
                [9020] = 1,
                [5062] = 1,
                [9068] = 1,
                [4240] = 2,
                [1247] = 2,
                [9021] = 2,
                [4106] = 4,
                [1249] = 4,
                [9023] = 4,
                [1245] = 10_000,
                [1365] = 10_000,
                [9039] = 10_000,
                [1272] = 10,
                [1858] = 10,
                [9047] = 10,
                [1278] = 10,
                [1923] = 10,
                [9056] = 10,
                [1275] = 10,
                [1886] = 10,
                [9026] = 10,
                [1273] = 30,
                [9024] = 30,
                [5795] = 30,
                [1859] = 30,
                [1924] = 30,
                [1279] = 30,
                [9029] = 30,
                [1276] = 30,
                [9027] = 30,
                [5060] = 30,
                [9066] = 30,
                [1274] = 60,
                [9025] = 60,
                [5796] = 60,
                [1280] = 60,
                [9030] = 60,
                [1277] = 60,
                [9028] = 60,
                [5061] = 7,
                [9067] = 7,
                // The shoptype.dat list whose menu each protection scroll opens.
                [1218] = 26,
                [9458] = 26,
                [1363] = 27,
                [9463] = 27,
                [1364] = 28,
                [1620] = 4,
                [13473] = 8,
                [9464] = 28,
                [9287] = 100,
                [9465] = 100,
                [9497] = 27,
                [9924] = 27,
                [9498] = 28,
                [9925] = 28,
                [9499] = 100,
                [9926] = 100,
                [13789] = 125,
                [13814] = 125,
                [13802] = 127,
                [13839] = 127,
                [13879] = 129,
                [13880] = 129,
                [13885] = 130,
                [5107] = (int)UpgradePacketType.UpgradeSpChiken,
                [907] = (int)UpgradePacketType.UpgradeSpChiken,
                [5207] = (int)UpgradePacketType.UpgradeSpPyjama,
                [900] = (int)UpgradePacketType.UpgradeSpPyjama,
                [13871] = (int)UpgradePacketType.UpgradeSpJajamaru,
                [908] = (int)UpgradePacketType.UpgradeSpJajamaru,
                [5519] = (int)UpgradePacketType.UpgradeSpPirate,
                [4099] = (int)UpgradePacketType.UpgradeSpPirate,
                [4100] = (int)UpgradePacketType.UpgradeSpPirate,
                // The Kenko Bead the Suction Funnel's description promises.
                [1173] = 1174,
                // The production coupon's description gives its 500 points. The durability coupon's
                // 300 matches the client's refusal below 300 missing points, not a stated amount.
                [1269] = 300,
                [1271] = 500,
                [1904] = 5,
                [5369] = 61,
                [9459] = 61,
                // The HP share each guardian angel's description gives.
                [2089] = 50,
                [10016] = 50,
                [2329] = 50,
                [10050] = 50,
                [2664] = 100,
                [2665] = 100,
                [2457] = 1,
            }
            // Minigame chests hold their tier.
            .WithRange(392, 396, vnum => vnum - 392)
            // A sealed tarot card opens into the tarot card it holds.
            .WithRange(1894, 1903, vnum => vnum + 2152)
            // The six divine scrolls take a card from +14 up to +20, one level each.
            .WithRange(13873, 13878, vnum => vnum - 13873 + 14);
    }
}
