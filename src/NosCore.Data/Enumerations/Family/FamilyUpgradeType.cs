//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Family
{
    /// <summary>The upgrade line a family upgrade item belongs to, from the third DATA column of Item.dat.</summary>
    public enum FamilyUpgradeType : byte
    {
        AttackAndDefence = 0,
        FoodAndSnacks = 1,
        TeleportCost = 2,
        Potions = 3,
        Warehouse = 4,
        MemberLimit = 5
    }
}
