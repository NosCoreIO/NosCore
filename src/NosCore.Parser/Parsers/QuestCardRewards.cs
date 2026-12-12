//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Quests that end with a card rather than a prize: quest.dat names no prize for them. One of the cards is
    // picked at random. The Sound Flower quest gives Sound Flower's Blessing or Sound Flower's Fever.
    public static class QuestCardRewards
    {
        public static readonly IReadOnlyDictionary<short, short[]> All = new Dictionary<short, short[]>
        {
            [5981] = [378, 379],
        };
    }
}
