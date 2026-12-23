//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The hero each synchronisation card calls up; the card data states the chance and the damage, not who comes.
    public static class SummonedHeroes
    {
        public static readonly IReadOnlyDictionary<short, short> ByCardId = new Dictionary<short, short>
        {
            [4352] = 2396,
            [4353] = 2396,
            [4354] = 2396,
            [4355] = 2397,
            [4356] = 2397,
            [4357] = 2397,
            [4358] = 2398,
            [4359] = 2398,
            [4360] = 2398,
            [4361] = 2399,
            [4362] = 2399,
            [4363] = 2399,
        };
    }
}
