//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers;

internal sealed record CookingStation(short Dialog, (short ItemVNum, short Amount, (short VNum, short Amount)[] Materials)[] Dishes)
{
    public static readonly IReadOnlyDictionary<short, CookingStation> ByVNum = new Dictionary<short, CookingStation>
    {
        [956] = new(10023, [
            (2290, 1, [(2116, 3), (2294, 5)]),
            (2288, 50, [(2115, 3), (2295, 10)]),
            (2289, 30, [(2117, 3), (2295, 18)])
        ]),
        [957] = new(10024, [
            (2291, 1, [(2116, 5), (2294, 5), (2296, 1)]),
            (2292, 50, [(2114, 5), (2115, 5), (2295, 12)]),
            (2293, 30, [(2117, 5), (2118, 5), (2295, 22)])
        ]),
        [959] = new(10026, [
            (2309, 1, [(2296, 1), (2307, 5), (2308, 5)]),
            (2303, 50, [(2294, 5), (2307, 1), (2308, 5)]),
            (2310, 30, [(2294, 5), (2307, 5), (2308, 1)])
        ])
    };
}
