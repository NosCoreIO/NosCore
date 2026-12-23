//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // Cards the server puts on a player by itself, and the event that does it.
    public static class CardTriggers
    {
        public static readonly IReadOnlyDictionary<short, CardTrigger> ByCardId = new Dictionary<short, CardTrigger>
        {
            [61] = CardTrigger.MissionEnded,
            [169] = CardTrigger.ArenaRevival,
            [319] = CardTrigger.SpouseInGroup,
            [684] = CardTrigger.LowLevelCharacter,
        };
    }
}
