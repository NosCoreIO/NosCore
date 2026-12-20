//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MagicArmourTests
    {
        private const short ArmourCard = 1790;
        private TestWorld World;
        private IAliveEntity Target;
        private Mock<IBuffService> Buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Target = (await World.CreateSessionAsync()).Character;
            Buffs = World.Freeze<Mock<IBuffService>>();
        }

        private void Armoured(int amount) =>
            Target.BuffState().NotNull()[ArmourCard] = new BuffInstance(ArmourCard, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = BCardEffect.MagicArmourFlat.Type(), SubType = BCardEffect.MagicArmourFlat.SubType(), FirstData = amount } });

        private Task<int> Hit(int damage) => World.Create<MagicArmourService>().AbsorbAsync(Target, damage);

        [TestMethod]
        public async Task TheArmourTakesBlowsUntilItsAmountIsSpent()
        {
            Armoured(1000);

            Assert.AreEqual(0, await Hit(400));
            Assert.AreEqual(0, await Hit(400));
            Buffs.Verify(b => b.RemoveAsync(It.IsAny<IAliveEntity>(), It.IsAny<short>()), Times.Never);

            Assert.AreEqual(200, await Hit(400));
            Buffs.Verify(b => b.RemoveAsync(Target, ArmourCard), Times.Once);
        }

        [TestMethod]
        public async Task WithoutArmourTheBlowIsUntouched()
        {
            Assert.AreEqual(400, await Hit(400));
        }

        [TestMethod]
        public async Task AThickSkinTakesBlowsUpToItsShareOfTheMaximumHp()
        {
            var pool = Target.MaxHp * 20 / 100;
            Target.BuffState().NotNull()[ArmourCard] = new BuffInstance(ArmourCard, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = BCardEffect.AbsorptionMaxHpAsDamage.Type(), SubType = BCardEffect.AbsorptionMaxHpAsDamage.SubType(), FirstData = 20 } });

            Assert.AreEqual(0, await Hit(pool - 1));
            Assert.AreEqual(9, await Hit(10));
            Buffs.Verify(b => b.RemoveAsync(Target, ArmourCard), Times.Once);
        }

        [TestMethod]
        public async Task AnExpiredArmourTakesNothing()
        {
            Target.BuffState().NotNull()[ArmourCard] = new BuffInstance(ArmourCard, BuffType.Good, null, Instant.MinValue,
                World.Clock.GetCurrentInstant(),
                new[] { new BCardDto { Type = BCardEffect.MagicArmourFlat.Type(), SubType = BCardEffect.MagicArmourFlat.SubType(), FirstData = 1000 } });

            Assert.AreEqual(400, await Hit(400));
        }

        [TestMethod]
        public async Task ABuffWithoutArmourTakesNothing()
        {
            Target.BuffState().NotNull()[ArmourCard] = new BuffInstance(ArmourCard, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = BCardEffect.ReflectionEnemyHpDecreased.Type(), SubType = BCardEffect.ReflectionEnemyHpDecreased.SubType(), FirstData = 1000 } });

            Assert.AreEqual(400, await Hit(400));
            Buffs.Verify(b => b.RemoveAsync(It.IsAny<IAliveEntity>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task ABlowThatDealsNothingLeavesTheArmourWhole()
        {
            Armoured(100);

            Assert.AreEqual(0, await Hit(0));
            Assert.AreEqual(0, await Hit(100));
            Buffs.Verify(b => b.RemoveAsync(Target, ArmourCard), Times.Once);
        }

        [TestMethod]
        public async Task TwoArmoursSpendOneAfterTheOther()
        {
            const short second = 1791;
            Armoured(100);
            Target.BuffState().NotNull()[second] = new BuffInstance(second, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = BCardEffect.MagicArmourFlat.Type(), SubType = BCardEffect.MagicArmourFlat.SubType(), FirstData = 100 } });

            Assert.AreEqual(0, await Hit(150));
            Assert.AreEqual(250, await Hit(300));
            Buffs.Verify(b => b.RemoveAsync(Target, ArmourCard), Times.Once);
            Buffs.Verify(b => b.RemoveAsync(Target, second), Times.Once);
        }
    }
}
