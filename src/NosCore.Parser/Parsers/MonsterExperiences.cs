//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Frost Land, Ice Desert and Bitoren Tundra monsters whose EXP column leaves them little or no experience.
    public static class MonsterExperiences
    {
        public static readonly IReadOnlyDictionary<short, int> All = new Dictionary<short, int>
        {
            [543] = 13_000,
            [544] = 8_500,
            [545] = 7_000,
            [546] = 4_300,
            [547] = 7_800,
            [551] = 3_700,
            [552] = 13_000,
            [555] = 21_000,
            [666] = 3_000,
            [668] = 9_000,
            [727] = 2_800,
            [728] = 15_000,
            [729] = 18_000,
        };
    }
}
