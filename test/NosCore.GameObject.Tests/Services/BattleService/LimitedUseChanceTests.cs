//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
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
    public class LimitedUseChanceTests
    {
        private const short Card = 4390;
        private TestWorld World;
        private IAliveEntity Bearer;
        private Mock<IRandomProvider> Random;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Bearer = (await World.CreateSessionAsync()).Character;
            Random = World.Freeze<Mock<IRandomProvider>>();
            Random.Setup(r => r.Next(0, 100)).Returns(0);
        }

        private static BCardDto BCard(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private void Carry(params BCardDto[] bCards) =>
            Bearer.BuffState().NotNull()[Card] = new BuffInstance(Card, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, bCards);

        private LimitedUseChanceService Service => World.Create<LimitedUseChanceService>();

        [TestMethod]
        public void ADodgeCardLandsOnlyAsOftenAsItsCap()
        {
            Carry(BCard(BCardEffect.DodgeChanceLimitedUses, 100, 1), BCard(BCardEffect.NextAttackHitsChanceLimitedUses, 100, 1));

            Assert.IsTrue(Service.TryDodge(Bearer));
            Assert.IsFalse(Service.TryDodge(Bearer));
            Assert.IsTrue(Service.TryGuaranteeHit(Bearer));
            Assert.IsFalse(Service.TryGuaranteeHit(Bearer));
        }

        [TestMethod]
        public void AFailedRollSpendsNoUse()
        {
            Carry(BCard(BCardEffect.DodgeChanceLimitedUses, 30, 1));
            Random.Setup(r => r.Next(0, 100)).Returns(50);

            Assert.IsFalse(Service.TryDodge(Bearer));

            Random.Setup(r => r.Next(0, 100)).Returns(10);
            Assert.IsTrue(Service.TryDodge(Bearer));
        }

        [TestMethod]
        public void CriticalHitsRaiseTheFinalCriticalDamageUpToTheCap()
        {
            Carry(BCard(BCardEffect.IncreaseCritDamageWithCount, 2, 3));
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(() => Bearer.BuffState().NotNull().Values.ToList());
            var equipment = new Mock<NosCore.GameObject.Services.EquipmentService.IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(NosCore.GameObject.Services.EquipmentService.EquipmentStats.None);
            var provider = BattleStats.Provider(buffs.Object, equipment.Object);
            var before = provider.GetStats(Bearer).FinalCriticalDamagePercent;

            for (var i = 0; i < 5; i++)
            {
                Service.CountCriticalHit(Bearer);
            }

            Assert.AreEqual(before + 6, provider.GetStats(Bearer).FinalCriticalDamagePercent);
        }

        [TestMethod]
        public void CriticalHitsTakenLowerTheFinalCriticalDamageTakenUpToTheCap()
        {
            Carry(BCard(BCardEffect.BlockCriticalDamageReducedPerHit, 4, 3));
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(() => Bearer.BuffState().NotNull().Values.ToList());
            var equipment = new Mock<NosCore.GameObject.Services.EquipmentService.IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(NosCore.GameObject.Services.EquipmentService.EquipmentStats.None);
            var provider = BattleStats.Provider(buffs.Object, equipment.Object);
            var before = provider.GetStats(Bearer).FinalCriticalDamageTakenPercent;

            Service.CountCriticalHitTaken(Bearer);
            Assert.AreEqual(before - 4, provider.GetStats(Bearer).FinalCriticalDamageTakenPercent);

            for (var i = 0; i < 4; i++)
            {
                Service.CountCriticalHitTaken(Bearer);
            }

            Assert.AreEqual(before - 12, provider.GetStats(Bearer).FinalCriticalDamageTakenPercent);
        }

        [TestMethod]
        public void CriticalHitsLandedDoNotCountAsTaken()
        {
            Carry(BCard(BCardEffect.BlockCriticalDamageReducedPerHit, 4, 3));

            Service.CountCriticalHit(Bearer);

            Assert.AreEqual(0, Bearer.BuffState().NotNull().Values.Single().CriticalHitsTaken);
        }

        [TestMethod]
        public void ACriticalDamageCapHoldsDownOnlyItsCountOfHeavyCriticals()
        {
            Carry(BCard(BCardEffect.VulcanoElementBuffCriticalDamageCap, 7000, 2));

            Assert.IsNull(Service.SpendCriticalDamageCap(Bearer, 5000));
            Assert.AreEqual(7000, Service.SpendCriticalDamageCap(Bearer, 9000));
            Assert.AreEqual(7000, Service.SpendCriticalDamageCap(Bearer, 9000));
            Assert.IsNull(Service.SpendCriticalDamageCap(Bearer, 9000));
        }
    }
}
