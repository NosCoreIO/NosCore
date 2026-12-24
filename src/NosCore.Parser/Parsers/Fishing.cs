//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    public sealed record FishGrade(short MinimumSize, short MaximumSize, int JobExperience, bool IsLegendary = false);

    // What fish.dat and Item.dat leave out about fishing.
    public static class Fishing
    {
        // The third DATA value of a fish in Item.dat. Its description gives the size.
        public static readonly IReadOnlyDictionary<int, FishGrade> Grades = new Dictionary<int, FishGrade>
        {
            [1] = new(5, 20, 960),
            [2] = new(30, 70, 3200),
            [3] = new(150, 400, 64000, IsLegendary: true),
        };

        // The title of each ground, in the order fish.dat numbers them.
        public static readonly IReadOnlyList<short> GroundTitles = [9409, 9410, 9411, 9412, 9413, 9414, 9415, 9416, 9417, 9418, 9419];
    }
}
