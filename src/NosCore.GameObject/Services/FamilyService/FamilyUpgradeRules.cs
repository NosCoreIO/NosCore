//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    // A family stores what a capacity line gives it (WarehouseSize, MaxSize), so how far it went along such a
    // line is read back from that capacity; a boost line stores how many of its levels were bought.
    public static class FamilyUpgradeRules
    {
        public static bool IsOwned(this FamilyDto family, FamilyUpgradeDto upgrade, IFamilyUpgradeService capacities) =>
            upgrade.UpgradeType == FamilyUpgradeType.AttackAndDefence
                ? family.AttackAndDefenceBoost > upgrade.UpgradeLevel
                : family.Capacity(upgrade.UpgradeType) >= capacities.Capacity(upgrade.UpgradeType, (byte)(upgrade.UpgradeLevel + 1));

        public static bool HasPrevious(this FamilyDto family, FamilyUpgradeDto upgrade, IFamilyUpgradeService capacities) =>
            upgrade.UpgradeLevel == 0
            || (upgrade.UpgradeType == FamilyUpgradeType.AttackAndDefence
                ? family.AttackAndDefenceBoost >= upgrade.UpgradeLevel
                : family.Capacity(upgrade.UpgradeType) >= capacities.Capacity(upgrade.UpgradeType, upgrade.UpgradeLevel));

        public static FamilyUpgradeState StateOf(this FamilyDto family, FamilyUpgradeDto upgrade, IFamilyUpgradeService capacities)
        {
            if (family.IsOwned(upgrade, capacities))
            {
                return FamilyUpgradeState.Purchased;
            }

            return family.FamilyLevel >= upgrade.FamilyLevelMinimum && family.HasPrevious(upgrade, capacities)
                ? FamilyUpgradeState.Purchasable
                : FamilyUpgradeState.Unavailable;
        }

        public static void Apply(this FamilyDto family, FamilyUpgradeDto upgrade, IFamilyUpgradeService capacities)
        {
            switch (upgrade.UpgradeType)
            {
                case FamilyUpgradeType.AttackAndDefence:
                    family.AttackAndDefenceBoost = (byte)(upgrade.UpgradeLevel + 1);
                    break;
                case FamilyUpgradeType.Warehouse:
                    family.WarehouseSize = capacities.Capacity(upgrade.UpgradeType, (byte)(upgrade.UpgradeLevel + 1));
                    break;
                case FamilyUpgradeType.MemberLimit:
                    family.MaxSize = capacities.Capacity(upgrade.UpgradeType, (byte)(upgrade.UpgradeLevel + 1));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(upgrade), upgrade.UpgradeType, null);
            }
        }

        /// <summary>The highest level the family bought along a boost line, if any.</summary>
        public static FamilyUpgradeDto? BoughtBoost(this FamilyDto family, IEnumerable<FamilyUpgradeDto> upgrades, FamilyUpgradeType type) =>
            upgrades
                .Where(s => s.UpgradeType == type && family.IsBoughtBoost(s))
                .MaxBy(s => s.UpgradeLevel);

        private static bool IsBoughtBoost(this FamilyDto family, FamilyUpgradeDto upgrade) => upgrade.UpgradeType switch
        {
            FamilyUpgradeType.AttackAndDefence => family.AttackAndDefenceBoost > upgrade.UpgradeLevel,
            _ => false
        };

        private static byte Capacity(this FamilyDto family, FamilyUpgradeType type) => type switch
        {
            FamilyUpgradeType.Warehouse => family.WarehouseSize,
            FamilyUpgradeType.MemberLimit => family.MaxSize,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        private static byte Capacity(this IFamilyUpgradeService capacities, FamilyUpgradeType type, byte level) => type switch
        {
            FamilyUpgradeType.Warehouse => capacities.GetWarehouseSize(level),
            FamilyUpgradeType.MemberLimit => capacities.GetMemberLimit(level),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
    }
}
