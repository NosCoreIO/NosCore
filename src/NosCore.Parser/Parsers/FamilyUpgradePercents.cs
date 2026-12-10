//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Family;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // What each level of a family boost line gives. The shop items carry no value in Item.dat: each
    // percentage is the one its English description gives.
    public static class FamilyUpgradePercents
    {
        public static readonly IReadOnlyDictionary<FamilyUpgradeType, short[]> All = new Dictionary<FamilyUpgradeType, short[]>
        {
            // "Increases the attack and defence power of family members and their NosMates by 1%", then
            // 2%, 4%, 6%, 8% and 10%.
            [FamilyUpgradeType.AttackAndDefence] = [1, 2, 4, 6, 8, 10],
            // "Reduces the cost of teleportation and ship voyages by 25%", then 50% and 75%.
            [FamilyUpgradeType.TeleportCost] = [25, 50, 75],
            // "Improves the restorative powers of food and snacks by 5%.", then 10% and 15%.
            [FamilyUpgradeType.FoodAndSnacks] = [5, 10, 15],
            // "Improves the restorative powers of potions by 5%.", then 10% and 15%.
            [FamilyUpgradeType.Potions] = [5, 10, 15],
        };

        /// <param name="level">0 for "Level 1".</param>
        public static short Of(FamilyUpgradeType type, byte level) =>
            All.TryGetValue(type, out var percents) && level < percents.Length ? percents[level] : (short)0;
    }
}
