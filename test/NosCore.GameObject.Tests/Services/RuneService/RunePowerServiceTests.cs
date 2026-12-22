//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.RuneService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.RuneService
{
    [TestClass]
    public class RunePowerServiceTests
    {
        private const short BearCard = 1940;
        private const short CurseCard = 1935;

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ATriggeredPowerAddsDamageByLevelAndItsCard(bool triggers)
        {
            var world = await TestWorld.CreateAsync();
            var attacker = (await world.CreateSessionAsync()).Character;
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = [Power(BCardEffect.BearPowerChance, 2, BearCard), Power(BCardEffect.CursePowerChance, 2, CurseCard)]
            });
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(triggers ? 0 : 99);
            var service = new RunePowerService(equipment.Object, new RuneCarvingService(), random.Object);

            var hit = service.Roll(attacker);

            Assert.AreEqual(triggers ? 23 * attacker.Level : 0, hit.Damage);
            CollectionAssert.AreEqual(triggers ? [BearCard] : System.Array.Empty<int>(), hit.Cards.Select(c => c.SecondData).ToArray());
        }

        private static BCardDto Power(BCardEffect effect, int chance, short card) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = chance, SecondData = card };
    }
}
