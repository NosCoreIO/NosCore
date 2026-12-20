//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BattleService;
using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.RaidService
{
    public static class RaidBoxRarity
    {
        public const int Lowest = -2;
        public const int Highest = 6;

        public static sbyte Roll(this IRandomProvider random, InstanceGift gift) =>
            gift.RandomRare ? (sbyte)random.Next(Lowest, Highest + 1) : (sbyte)0;
    }
}
