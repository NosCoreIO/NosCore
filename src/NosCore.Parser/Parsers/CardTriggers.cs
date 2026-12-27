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
            [490] = CardTrigger.ArenaTeamOfOneClass,
            [491] = CardTrigger.ArenaTeamOfThreeClasses,
            [684] = CardTrigger.LowLevelCharacter,
            [861] = CardTrigger.FullBellyI,
            [862] = CardTrigger.FullBellyII,
            [863] = CardTrigger.FullBellyIII,
            [1420] = CardTrigger.BlowAbsorbed,
            [1424] = CardTrigger.LowChampionLevelCharacter,
        };

        // The last champion level that still gets a card given for being low.
        public static readonly IReadOnlyDictionary<short, byte> LastChampionLevel = new Dictionary<short, byte>
        {
            [1424] = 79,
        };
    }
}
