//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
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
    public class DamageShareCardTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        private static BCardDto Card(BCardEffect effect, int first, int second = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private static BuffInstance Buff(BuffType type, params BCardDto[] bCards) =>
            new(CardId: 1, BuffType: type, Caster: null, StartedAt: Instant.MinValue, ExpiresAt: Instant.MaxValue, BCards: bCards);

        private static CombatStats StatsOf(int hp, IEnumerable<BuffInstance> buffs)
        {
            var entity = new Mock<INonPlayableEntity>();
            entity.SetupGet(e => e.NpcMonster).Returns(new NpcMonsterDto { MagicDefence = 200, DamageMinimum = 50, DamageMaximum = 50 });
            entity.SetupGet(e => e.Level).Returns((byte)1);
            entity.SetupGet(e => e.HeroLevel).Returns((byte)0);
            entity.SetupGet(e => e.Hp).Returns(hp);
            entity.SetupGet(e => e.MaxHp).Returns(1000);

            var buffService = new Mock<IBuffService>();
            buffService.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(buffs.ToList());
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            return BattleStats.Provider(buffService.Object, equipment.Object).GetStats(entity.Object);
        }

        private static CombatStats StatsWith(int hp, params BCardDto[] bCards) => StatsOf(hp, [Buff(BuffType.Good, bCards)]);

        [TestMethod]
        public void DamageTakenShrinksWithTheMissingHp()
        {
            Assert.AreEqual(0, StatsWith(1000, Card(BCardEffect.MultAttackDamageTakenReducedByMissingHp, 3)).DamageTakenPercent);
            Assert.AreEqual(-20, StatsWith(400, Card(BCardEffect.MultAttackDamageTakenReducedByMissingHp, 3)).DamageTakenPercent);
        }

        [TestMethod]
        public void DamageDealtGrowsWithTheMissingHp()
        {
            Assert.AreEqual(15, StatsWith(400, Card(BCardEffect.MultAttackDamageDealtIncreasedByMissingHp, 4)).DamageDealtPercent);
        }

        [TestMethod]
        public void EachDebuffLowersTheDamageTakenUpToTheCap()
        {
            var shield = Buff(BuffType.Good, Card(BCardEffect.MultDefenceDamageReducedPerDebuffStack, 5, 12));

            Assert.AreEqual(0, StatsOf(1000, [shield]).DamageTakenPercent);
            Assert.AreEqual(-10, StatsOf(1000, [shield, Buff(BuffType.Bad), Buff(BuffType.Bad)]).DamageTakenPercent);
            Assert.AreEqual(-12, StatsOf(1000, [shield, Buff(BuffType.Bad), Buff(BuffType.Bad), Buff(BuffType.Bad)]).DamageTakenPercent);
        }

        [TestMethod]
        public void ACurseRaisesTheDamageTakenPerDebuff()
        {
            var curse = Buff(BuffType.Bad, Card(BCardEffect.MultDefenceDamageIncreasedPerDebuffStack, 2, 10));

            Assert.AreEqual(4, StatsOf(1000, [curse, Buff(BuffType.Bad)]).DamageTakenPercent);
        }

        [TestMethod]
        public void AttackGainsAShareOfTheMagicDefence()
        {
            var stats = StatsWith(1000, Card(BCardEffect.IncreaseAttackByMagicRes, 10));

            Assert.AreEqual(70, stats.MinHit);
            Assert.AreEqual(70, stats.MaxDistance);
            Assert.AreEqual(70, stats.MaxMagic);
        }

        [TestMethod]
        public void TheDamageCalculatorAppliesBothShares()
        {
            World.Random.Setup(r => r.NextDouble()).Returns(0.99);
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            var calculator = World.Create<DamageCalculator>();
            var attacker = new CombatStats { Level = 50, MinHit = 1000, MaxHit = 1000, HitRate = 5000, Morale = 50, IsPlayer = true };
            var defender = new CombatStats { Level = 50 };
            var skill = new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
                TargetType: 0, Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

            var plain = calculator.Calculate(attacker, defender, skill).Damage;

            Assert.AreEqual(plain * 120 / 100, calculator.Calculate(attacker with { DamageDealtPercent = 20 }, defender, skill).Damage);
            Assert.AreEqual(plain * 70 / 100, calculator.Calculate(attacker, defender with { DamageTakenPercent = -30 }, skill).Damage);
        }

        [TestMethod]
        [DataRow(0, true)]
        [DataRow(8, true)]
        [DataRow(9, false)]
        public void AWeaponUpgradedPastTheArmourAndTheMarginIsNotWeakened(int upgrade, bool weakened)
        {
            var stats = new CombatStats { DefenceUpgrade = 4, Defence = 100, Level = 50, Morale = 50 };

            var plain = Hit(Attacker with { MeleeUpgrade = upgrade }, stats);
            var hit = Hit(Attacker with { MeleeUpgrade = upgrade }, stats with { LowUpgradeAttack = [new(4, -60)] });

            Assert.AreEqual(weakened, hit < plain);
        }

        [TestMethod]
        public void TheAttackersLevelDoesNotLiftTheWeakening()
        {
            var stats = new CombatStats { DefenceUpgrade = 4, Level = 40, Morale = 40, LowUpgradeAttack = [new(4, -60)] };

            Assert.AreEqual(Hit(Attacker, stats) + 40, Hit(Attacker with { Level = 90, Morale = 90 }, stats));
        }

        [TestMethod]
        public void TheWeakeningComesBeforeTheDefenceAndSparesTheElement()
        {
            var stats = new CombatStats { Level = 50, Morale = 50, Defence = 100, LowUpgradeAttack = [new(0, -60)] };
            var fiery = Attacker with { Element = 1, ElementRate = 100 };

            // An attack of 1000 and the flat 15.
            Assert.AreEqual(1015 * 40 / 100 - 100, Hit(Attacker, stats));
            Assert.AreEqual(Hit(fiery, stats with { LowUpgradeAttack = null }) - Hit(Attacker, stats with { LowUpgradeAttack = null }),
                Hit(fiery, stats) - Hit(Attacker, stats));
        }

        private static CombatStats Attacker => new() { Level = 50, MinHit = 1000, MaxHit = 1000, HitRate = 5000, Morale = 50, IsPlayer = true };

        private int Hit(CombatStats attacker, CombatStats defender)
        {
            World.Random.Setup(r => r.NextDouble()).Returns(0.99);
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            return World.Create<DamageCalculator>().Calculate(attacker, defender, new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0,
                AttackAnimation: 0, CastEffect: 0, Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
                TargetType: 0, Element: attacker.Element, MpCost: 0, BCards: [])).Damage;
        }

        [TestMethod]
        public void AWeakeningForLowUpgradesKeepsItsMargin()
        {
            CollectionAssert.AreEqual(new[] { new LowUpgradeAttack(4, -30) },
                StatsWith(1000, Card(BCardEffect.AbsorptionAllAttackDecreased, 4, 30)).LowUpgradeAttack?.ToArray());
        }

        [TestMethod]
        public void ALowUpgradeWeakeningOfOneKindLeavesTheOtherKindsAlone()
        {
            World.Random.Setup(r => r.NextDouble()).Returns(0.99);
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            var calculator = World.Create<DamageCalculator>();
            var attacker = new CombatStats { Level = 50, MinHit = 1000, MaxHit = 1000, HitRate = 5000, Morale = 50, IsPlayer = true };
            var skill = new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
                TargetType: 0, Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());
            var plain = calculator.Calculate(attacker, new CombatStats { Level = 50 }, skill).Damage;

            Assert.AreEqual(plain, calculator.Calculate(attacker,
                new CombatStats { Level = 50, LowUpgradeAttack = [new(4, -30, AttackKind.Magical)] }, skill).Damage);
            Assert.IsTrue(plain > calculator.Calculate(attacker,
                new CombatStats { Level = 50, LowUpgradeAttack = [new(4, -30, AttackKind.Melee)] }, skill).Damage);
        }
    }
}
