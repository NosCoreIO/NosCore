//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The monsters a skill calls up, each with its weight in the draw.
    public static class SkillSummons
    {
        public static readonly IReadOnlyDictionary<short, (short Monster, byte Weight)[]> All = new Dictionary<short, (short, byte)[]>
        {
            // Meteor Storm: a trace of 129 meteors shows the first kind about seven times in ten.
            [1331] = [(2352, 7), (2353, 3)],
            // Super Abracadabra: its four dark clones, of which none comes twice.
            [1138] = [(2112, 1), (2113, 1), (2114, 1), (2115, 1)],
        };
    }
}
