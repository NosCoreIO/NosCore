//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DropRarityServiceTests : SpecBase
    {
        private sbyte _rarity;

        [TestMethod]
        [DataRow(0, 7)]
        [DataRow(19, 7)]
        [DataRow(20, 6)]
        [DataRow(30, 5)]
        [DataRow(50, 4)]
        [DataRow(100, 3)]
        [DataRow(150, 2)]
        [DataRow(300, 1)]
        [DataRow(400, 0)]
        [DataRow(600, -1)]
        [DataRow(700, -2)]
        [DataRow(799, -2)]
        [DataRow(800, 0)]
        [DataRow(999, 0)]
        public async Task ADroppedWeaponGetsTheRarityOfItsRoll(int roll, int rarity)
        {
            await new Spec("A dropped weapon gets the rarity of its roll")
                .Given(TheRollIs_, roll)
                .When(RollingFor_, ItemType.Weapon)
                .Then(TheRarityShouldBe_, rarity)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppedArmourRollsToo()
        {
            await new Spec("Dropped armour rolls a rarity too")
                .Given(TheRollIs_, 0)
                .When(RollingFor_, ItemType.Armor)
                .Then(TheRarityShouldBe_, 7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherDropsStayAtRarityZero()
        {
            await new Spec("A dropped item that is not a weapon or armour stays at rarity 0")
                .Given(TheRollIs_, 0)
                .When(RollingFor_, ItemType.Jewelery)
                .Then(TheRarityShouldBe_, 0)
                .ExecuteAsync();
        }

        private void TheRollIs_(int roll)
        {
            World.Random.Setup(r => r.Next(0, 1000)).Returns(roll);
        }

        private void RollingFor_(ItemType type)
        {
            _rarity = World.Create<DropRarityService>().Roll(new Item { ItemType = type });
        }

        private void TheRarityShouldBe_(int rarity)
        {
            Assert.AreEqual((sbyte)rarity, _rarity);
        }
    }
}
