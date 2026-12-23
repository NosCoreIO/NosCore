//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // Specialist cards whose element is set here rather than guessed from their resistances.
    public static class ItemElements
    {
        public static readonly IReadOnlyDictionary<short, ElementType> ByVNum = new Dictionary<short, ElementType>
        {
            [901] = ElementType.Fire,
            [903] = ElementType.Water,
            [906] = ElementType.Light,
            [909] = ElementType.Light,
            // The Pet Trainer's card: its four resistances are equal, its skills are all of the shadow.
            [8569] = ElementType.Dark,
            [8580] = ElementType.Dark,
        };
    }
}
