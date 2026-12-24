//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;

namespace NosCore.Parser.Parsers
{
    // The stone that perfects each specialist card, by its morph, as the client's window asks for it.
    public static class PerfectionStones
    {
        public static readonly IReadOnlyDictionary<short, MaterialType> ByMorph = new Dictionary<short, MaterialType>
        {
            [2] = MaterialType.SmallRubyOfCompletion,
            [6] = MaterialType.SmallRubyOfCompletion,
            [9] = MaterialType.SmallRubyOfCompletion,
            [12] = MaterialType.SmallRubyOfCompletion,
            [3] = MaterialType.SmallSapphireOfCompletion,
            [4] = MaterialType.SmallSapphireOfCompletion,
            [14] = MaterialType.SmallSapphireOfCompletion,
            [5] = MaterialType.SmallObsidianOfCompletion,
            [11] = MaterialType.SmallObsidianOfCompletion,
            [15] = MaterialType.SmallObsidianOfCompletion,
            [7] = MaterialType.SmallTopazOfCompletion,
            [10] = MaterialType.SmallTopazOfCompletion,
            [13] = MaterialType.SmallTopazOfCompletion,
            [29] = MaterialType.SmallRubyOfCompletion,
            [31] = MaterialType.SmallSapphireOfCompletion,
            [33] = MaterialType.SmallTopazOfCompletion,
            [34] = MaterialType.SmallObsidianOfCompletion,
        }
            .WithRange(17, 19, MaterialType.RubyOfCompletion)
            .WithRange(20, 22, MaterialType.SapphireOfCompletion)
            .WithRange(23, 25, MaterialType.ObsidianOfCompletion)
            .WithRange(26, 28, MaterialType.TopazOfCompletion)
            .WithRange(39, 42, MaterialType.OrcHerosJewel)
            .WithRange(45, 48, MaterialType.AncientMagicDragonCrystal)
            .WithRange(51, 54, MaterialType.RichEnergySource)
            .WithRange(55, 58, MaterialType.PolishedDimensiolith);
    }
}
