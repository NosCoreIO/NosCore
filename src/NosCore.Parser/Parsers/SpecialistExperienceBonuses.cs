//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Cards that raise the experience a worn specialist earns. Card.dat leaves their effect rows empty and
    // BCard.dat has no specialist experience type, so the percent comes from the item text.
    public static class SpecialistExperienceBonuses
    {
        public static readonly IReadOnlyDictionary<short, short> All = new Dictionary<short, short>
        {
            [146] = 50,
        };
    }
}
