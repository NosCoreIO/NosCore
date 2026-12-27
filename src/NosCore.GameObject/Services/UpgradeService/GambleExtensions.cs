//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.GambleService;

namespace NosCore.GameObject.Services.UpgradeService
{
    public static class GambleExtensions
    {
        // The highest rarity whose threshold is above the roll, which has to be below the threshold of rarity 1.
        public static sbyte PickRarity(this IGambleService gamble, double roll)
        {
            var rarity = gamble.MaxRarity;
            while (rarity > 1 && roll >= gamble.GetThreshold(rarity))
            {
                rarity--;
            }

            return rarity;
        }
    }
}
