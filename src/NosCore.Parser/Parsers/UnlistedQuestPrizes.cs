//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Prizes qstprize.dat does not list. The closing dialog of a specialist card quest line hands over the
    // card, and claiming the line's last quest pays it out: the Pyjama card, then the first to fourth
    // card of the character's class. Quest 5998 is no last quest: its closing dialog lends the card
    // time-space 670 is played with.
    public static class UnlistedQuestPrizes
    {
        public static readonly IReadOnlyList<UnlistedQuestPrize> All =
        [
            new(2007, QuestRewardType.WearItem, 900),
            new(2013, QuestRewardType.ClassItem, 901, 903, 905),
            new(2020, QuestRewardType.ClassItem, 902, 904, 906),
            new(2095, QuestRewardType.ClassItem, 909, 911, 913),
            new(2134, QuestRewardType.ClassItem, 910, 912, 914),
            new(5998, QuestRewardType.ClassItem, 4494, 4495, 4496),
        ];
    }

    public sealed record UnlistedQuestPrize(short QuestId, QuestRewardType RewardType, params short[] ItemVNums)
    {
        // Ids below zero keep clear of qstprize.dat's own.
        public short QuestRewardId => (short)-QuestId;
    }
}
