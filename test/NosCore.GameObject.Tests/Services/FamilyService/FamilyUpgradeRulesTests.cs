//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyUpgradeRulesTests
    {
        private readonly FamilyUpgradeService _capacities = new();

        private static FamilyUpgradeDto Warehouse(byte level, byte minimum) =>
            new() { UpgradeType = FamilyUpgradeType.Warehouse, UpgradeLevel = level, FamilyLevelMinimum = minimum };

        private static FamilyUpgradeDto Members(byte level, byte minimum) =>
            new() { UpgradeType = FamilyUpgradeType.MemberLimit, UpgradeLevel = level, FamilyLevelMinimum = minimum };

        private FamilyDto Family(byte level, byte warehouseSize = 0, byte maxSize = 50) =>
            new() { Name = "Testers", FamilyLevel = level, WarehouseSize = warehouseSize, MaxSize = maxSize, FamilyMessage = string.Empty };

        [TestMethod]
        public void TheFirstUpgradeOfALineNeedsNoUpgradeBeforeIt()
        {
            var family = Family(2);

            Assert.IsTrue(family.HasPrevious(Warehouse(0, 2), _capacities));
            Assert.IsFalse(family.IsOwned(Warehouse(0, 2), _capacities));
        }

        [TestMethod]
        public void AnExpansionNeedsTheUpgradeBeforeIt()
        {
            Assert.IsFalse(Family(10).HasPrevious(Warehouse(1, 7), _capacities));
        }

        [TestMethod]
        public void AnExpansionIsReachableOnceTheUpgradeBeforeItIsOwned()
        {
            var family = Family(10, _capacities.GetWarehouseSize(1));

            Assert.IsTrue(family.IsOwned(Warehouse(0, 2), _capacities));
            Assert.IsTrue(family.HasPrevious(Warehouse(1, 7), _capacities));
            Assert.IsFalse(family.IsOwned(Warehouse(1, 7), _capacities));
        }

        [TestMethod]
        public void AnUpgradeIsOwnedWhateverTheFamilyLevel()
        {
            Assert.IsTrue(Family(1, _capacities.GetWarehouseSize(2)).IsOwned(Warehouse(1, 7), _capacities));
        }

        [TestMethod]
        [DataRow(FamilyUpgradeType.AttackAndDefence)]
        [DataRow(FamilyUpgradeType.TeleportCost)]
        [DataRow(FamilyUpgradeType.FoodAndSnacks)]
        [DataRow(FamilyUpgradeType.Potions)]
        public void ABoostIsBoughtOneLevelAtATime(FamilyUpgradeType boost)
        {
            var family = Family(10);
            var levels = Enumerable.Range(0, 3).Select(level => new FamilyUpgradeDto { UpgradeType = boost, UpgradeLevel = (byte)level }).ToList();
            Assert.IsNull(family.BoughtBoost(levels, boost));

            foreach (var level in levels)
            {
                Assert.IsTrue(family.HasPrevious(level, _capacities));
                Assert.IsFalse(family.IsOwned(level, _capacities));
                Assert.IsFalse(levels.Any(l => l.UpgradeLevel > level.UpgradeLevel && family.HasPrevious(l, _capacities)));

                family.Apply(level, _capacities);

                Assert.IsTrue(family.IsOwned(level, _capacities));
                Assert.AreSame(level, family.BoughtBoost(levels, boost));
            }

            Assert.IsNull(family.BoughtBoost(levels.Select(l => new FamilyUpgradeDto { UpgradeType = Other(boost), UpgradeLevel = l.UpgradeLevel }), Other(boost)));
        }

        private static FamilyUpgradeType Other(FamilyUpgradeType boost) =>
            boost == FamilyUpgradeType.Potions ? FamilyUpgradeType.FoodAndSnacks : FamilyUpgradeType.Potions;

        [TestMethod]
        public void TheMemberLineIsReadFromTheMemberLimit()
        {
            var family = Family(10, maxSize: _capacities.GetMemberLimit(1));

            Assert.IsTrue(family.IsOwned(Members(0, 5), _capacities));
            Assert.IsTrue(family.HasPrevious(Members(1, 9), _capacities));
            Assert.IsFalse(family.IsOwned(Members(1, 9), _capacities));
            Assert.IsFalse(family.IsOwned(Warehouse(0, 2), _capacities));
        }

        [TestMethod]
        public void ApplyingAWarehouseUpgradeGrowsOnlyTheWarehouse()
        {
            var family = Family(2);

            family.Apply(Warehouse(0, 2), _capacities);

            Assert.AreEqual(_capacities.GetWarehouseSize(1), family.WarehouseSize);
            Assert.AreEqual(50, family.MaxSize);
        }

        [TestMethod]
        public void ApplyingAMemberUpgradeRaisesOnlyTheMemberLimit()
        {
            var family = Family(5);

            family.Apply(Members(0, 5), _capacities);

            Assert.AreEqual(_capacities.GetMemberLimit(1), family.MaxSize);
            Assert.AreEqual(0, family.WarehouseSize);
        }

        private static FamilyUpgradeDto Boost(byte level, byte minimum) =>
            new() { UpgradeType = FamilyUpgradeType.AttackAndDefence, UpgradeLevel = level, FamilyLevelMinimum = minimum };

        [TestMethod]
        public void TheAttackAndDefenceLineIsReadFromTheLevelsBought()
        {
            var family = Family(10);
            family.AttackAndDefenceBoost = 1;

            Assert.IsTrue(family.IsOwned(Boost(0, 3), _capacities));
            Assert.IsFalse(family.IsOwned(Boost(1, 6), _capacities));
            Assert.IsTrue(family.HasPrevious(Boost(1, 6), _capacities));
            Assert.IsFalse(family.HasPrevious(Boost(2, 10), _capacities));
        }

        [TestMethod]
        public void ApplyingABoostRecordsTheLevelBought()
        {
            var family = Family(10);

            family.Apply(Boost(0, 3), _capacities);

            Assert.AreEqual(1, family.AttackAndDefenceBoost);
            Assert.AreEqual(0, family.WarehouseSize);
        }
    }
}
