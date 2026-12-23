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
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SpecialistGaugeService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageReflectionTests
    {
        private TestWorld World;
        private IAliveEntity Attacker;
        private IAliveEntity Defender;
        private List<BuffInstance> Buffs;
        private int Roll;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Attacker = (await World.CreateSessionAsync()).Character;
            Defender = (await World.CreateSessionAsync()).Character;
            Roll = 0;
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => Roll);
            Buffs = new List<BuffInstance>();
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.Is<IAliveEntity>(e => ReferenceEquals(e, Defender))))
                .Returns(Buffs);
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(g => g.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None);
        }

        private void Holding(BCardEffect effect, int first, int second = 0) =>
            Buffs.Add(new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                new[] { new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second } }));

        private Task TakeHit(int damage, bool critical = false) =>
            World.Create<DamageReflectionService>().ReflectAsync(Defender, Attacker, damage, critical);

        [TestMethod]
        public async Task ACriticalHitIsReflectedOnlyWhenItIsCritical()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectCritOnDefence, 100, 40);

            await TakeHit(100);
            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);

            await TakeHit(100, critical: true);
            Assert.AreEqual(Attacker.MaxHp - 40, Attacker.Hp);
        }

        [TestMethod]
        [DataRow(false, 0)]
        [DataRow(true, 20)]
        public async Task AHeatedShieldReflectsOnlyUnderHighHeating(bool highlyHeated, int reflected)
        {
            Attacker.Hp = Attacker.MaxHp;
            World.Freeze<Mock<ISpecialistGaugeService>>().Setup(g => g.IsHighlyHeated(It.IsAny<PlayerComponentBundle>())).Returns(highlyHeated);
            Holding(BCardEffect.HeatPointsEnemyHpReducedByDamageTakenOnHighHeating, 20);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp - reflected, Attacker.Hp);
        }

        [TestMethod]
        public async Task ReflectionPowerSendsAShareOfTheDamageBack()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectOnDefence, 100, 20);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp - 20, Attacker.Hp);
        }

        [TestMethod]
        public async Task ReflectedDamageTakesNoHpFromAShieldedAttacker()
        {
            Attacker.Hp = Attacker.MaxHp;
            World.Freeze<Mock<IBuffService>>().Setup(b => b.HasEffect(It.Is<IAliveEntity>(e => ReferenceEquals(e, Attacker)),
                BCardEffect.HideBarrelSkillNoHpConsumption)).Returns(true);
            Holding(BCardEffect.ReflectOnDefence, 100, 20);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }

        [TestMethod]
        public async Task AFailedChanceReflectsNothing()
        {
            Attacker.Hp = Attacker.MaxHp;
            Roll = 60;
            Holding(BCardEffect.ReflectOnDefence, 50, 20);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }

        [TestMethod]
        public async Task TheReflectionIsCappedAtHalfTheDefendersMaximumHp()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectOnDefence, 100, 100);

            await TakeHit(Defender.MaxHp * 4);

            Assert.AreEqual(Attacker.MaxHp - Defender.MaxHp / 2, Attacker.Hp);
        }

        [TestMethod]
        public async Task AReflectedBlowEndsTheAttackersEffectsThatStopOnDamage()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 30);

            await TakeHit(100);

            World.Freeze<Mock<IBuffService>>().Verify(b => b.RemoveEffectAsync(Attacker, BCardEffect.SeSpecialistEndsOnDamageTaken), Times.Once);
        }

        [TestMethod]
        public async Task AReflectionNeverKillsTheAttacker()
        {
            Attacker.Hp = 5;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 100);

            await TakeHit(100);

            Assert.AreEqual(1, Attacker.Hp);
        }

        [TestMethod]
        public async Task BoilingOverCostsTheAttackerAShareOfTheDamage()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 30);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp - 30, Attacker.Hp);
        }

        [TestMethod]
        public async Task AShackleGivesTheAttackerMp()
        {
            Attacker.Mp = 0;
            Holding(BCardEffect.ReflectionEnemyMpIncreased, 20);

            await TakeHit(100);

            Assert.AreEqual(20, Attacker.Mp);
        }

        [TestMethod]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFrom, 100, 100)]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFromNegated, 100, 100)]
        [DataRow(BCardEffect.DamageConvertingSkillReflectMaximumReceivedDamage, 100, 100)]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFrom, 30, 30)]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFrom, 5000, 100)]
        public async Task AFullReflectionSendsTheBlowBackUpToItsValue(BCardEffect effect, int value, int reflected)
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(effect, value);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp - reflected, Attacker.Hp);
        }

        [TestMethod]
        public async Task WithoutTheseCardsNothingChanges()
        {
            Attacker.Hp = Attacker.MaxHp;

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }

        [TestMethod]
        public async Task AFailedNegatedReflectionRollReflectsNothing()
        {
            Attacker.Hp = Attacker.MaxHp;
            Roll = 60;
            Holding(BCardEffect.ReflectOnDefenceNegated, 50, 100);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }

        [TestMethod]
        public async Task AHealingReflectionGivesTheAttackerHpUpToItsMaximum()
        {
            Attacker.Hp = Attacker.MaxHp - 10;
            Holding(BCardEffect.ReflectionEnemyHpIncreased, 50);

            await TakeHit(100);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
            World.Freeze<Mock<IBuffService>>().Verify(b => b.RemoveEffectAsync(Attacker, BCardEffect.SeSpecialistEndsOnDamageTaken), Times.Never);
        }

        [TestMethod]
        public async Task AManaBurnTakesTheAttackersMpDownToNothing()
        {
            Attacker.Mp = 30;
            Holding(BCardEffect.ReflectionEnemyMpDecreased, 50);

            await TakeHit(100);

            Assert.AreEqual(0, Attacker.Mp);
        }

        [TestMethod]
        public async Task ABlowOnItselfIsNotReflected()
        {
            Defender.Hp = Defender.MaxHp;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 30);

            await World.Create<DamageReflectionService>().ReflectAsync(Defender, Defender, 100);

            Assert.AreEqual(Defender.MaxHp, Defender.Hp);
        }

        [TestMethod]
        public async Task ADeadAttackerIsNotHurtAgain()
        {
            Attacker.Hp = 0;
            ((NosCore.GameObject.Ecs.PlayerComponentBundle)Attacker).IsAlive = false;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 30);

            await TakeHit(100);

            Assert.AreEqual(0, Attacker.Hp);
        }

        [TestMethod]
        public async Task ANothingBlowReflectsNothing()
        {
            Attacker.Hp = Attacker.MaxHp;
            Holding(BCardEffect.ReflectionEnemyHpDecreased, 30);

            await TakeHit(0);

            Assert.AreEqual(Attacker.MaxHp, Attacker.Hp);
        }
    }
}
