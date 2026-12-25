//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services
{
    [TestClass]
    public class TrainedSpecialistTests
    {
        private const short Card = 912;

        [TestMethod]
        public async Task ATrainedCardArrivesWithItsLevelUpgradeAndPoints()
        {
            var card = await CreateCardAsync(new TrainedSpecialistDto
                { ItemVNum = Card, SpLevel = 80, Upgrade = 10, SlDamage = 100, SlDefence = 20, SlElement = 30, SlHp = 40 });

            Assert.AreEqual((80, 10), (card.SpLevel, card.Upgrade));
            Assert.AreEqual((100, 20, 30, 40), (card.SlDamage, card.SlDefence, card.SlElement, card.SlHp));
        }

        [TestMethod]
        public async Task AnyOtherCardStartsAtLevelOneWithNothingSpent()
        {
            var card = await CreateCardAsync(new TrainedSpecialistDto { ItemVNum = Card + 1, SpLevel = 80, Upgrade = 10, SlDamage = 100 });

            Assert.AreEqual((1, 0, 0), (card.SpLevel, card.Upgrade, card.SlDamage));
        }

        private static async Task<SpecialistInstance> CreateCardAsync(TrainedSpecialistDto trained)
        {
            var world = await TestWorld.CreateAsync();
            world.Inject(new List<TrainedSpecialistDto> { trained });
            return (SpecialistInstance)world.GenerateItemProvider().Create(Card);
        }
    }
}
