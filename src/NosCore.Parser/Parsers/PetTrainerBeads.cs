//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // The empty pet beads whose description reads "Can only contain 6-star pets."; Item.dat gives them the same
    // box effect as the plain Pet Bead.
    public static class PetTrainerBeads
    {
        public static readonly IReadOnlySet<short> All = new HashSet<short> { 8570, 8581 };
    }
}
