//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageAbsorptionTests
    {
        private TestWorld World;
        private IAliveEntity Target;
        private List<BuffInstance> Buffs;
        private double Roll;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Target = (await World.CreateSessionAsync()).Character;
            Buffs = new List<BuffInstance>();
            Roll = 0.5;
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(Buffs);
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None);
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.NextDouble()).Returns(() => Roll);
        }

        private void Holds(BCardEffect effect, int chance, int share) =>
            Buffs.Add(new BuffInstance(88, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[]
                {
                    new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = chance, SecondData = share }
                }));

        private int? Hit(int damage) => World.Create<DamageAbsorptionService>().Absorb(Target, damage);

        [TestMethod]
        public void AnAbsorbedBlowHealsItsShare()
        {
            Holds(BCardEffect.AbsorptionAndPowerSkillAddDamageToHp, 60, 30);

            Assert.AreEqual(-120, Hit(400));
        }

        [TestMethod]
        public void TheOtherCardTakesItsShareFromHpInstead()
        {
            Holds(BCardEffect.AbsorptionAndPowerSkillRemoveDamnageFromHp, 60, 30);

            Assert.AreEqual(120, Hit(400));
        }

        [TestMethod]
        public void AFailedRollLeavesTheBlowAlone()
        {
            Holds(BCardEffect.AbsorptionAndPowerSkillAddDamageToHp, 40, 30);

            Assert.IsNull(Hit(400));
        }

        [TestMethod]
        public void WithoutTheCardNothingIsAbsorbed()
        {
            Assert.IsNull(Hit(400));
        }
    }
}
