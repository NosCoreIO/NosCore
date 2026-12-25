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
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Types 4/51, 84/11, 84/21, 86/3x, 90/1x, 93, 96/3x, 98 and 114: element percentages, chances
    // tied to an element or a monster's level, ignored defence and damage to monsters.
    [TestClass]
    public class ElementAndChanceDamageCardTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Random.Setup(r => r.NextDouble()).Returns(0.2);
        }

        private static BCardDto Card(BCardEffect effect, short first, short second = 0) =>
            new()
            {
                Type = effect.Type(),
                SubType = effect.SubType(),
                FirstData = first,
                SecondData = second
            };

        private static CombatStats StatsWith(byte element, params BCardDto[] bCards)
        {
            var monster = new NpcMonsterDto { Element = element, DamageMinimum = 50, DamageMaximum = 50 };

            return MonsterUnderBuff.Stats(monster, bCards);
        }

        [TestMethod]
        public void AMonsterIsMarkedAsOne()
        {
            Assert.IsTrue(StatsWith(0).IsMonster);
        }

        [TestMethod]
        public void AnElementPercentCountsOnlyForTheBearersOwnElement()
        {
            var stats = StatsWith(1,
                Card(BCardEffect.ElementPercentageIncreaseFireElement, 20),
                Card(BCardEffect.ElementPercentageIncreaseAllElements, 5),
                Card(BCardEffect.ElementPercentageIncreaseWaterElement, 50));

            Assert.AreEqual(25, stats.ElementPercent);
        }

        [TestMethod]
        [DataRow((byte)4, (byte)0)]
        [DataRow((byte)3, (byte)3)]
        public void NullifyingTheShadowElementOnlySilencesShadowHits(byte element, byte expected)
        {
            var stats = StatsWith(element, Card(BCardEffect.NoCharacteristicValueDarkElementNullified, 0));

            Assert.AreEqual(expected, ElementalDamage.HitElement(stats, new SkillInfo(0, 0, 0, 0, 0, 0, 0,
                TargetHitType.SingleTargetHit, 1, 0, 0, element, 0, [])));
        }

        [TestMethod]
        public void AnElementalDamageChanceKeepsItsElement()
        {
            var stats = StatsWith(0,
                Card(BCardEffect.WaterDamageIncreasedChance, 10, 30),
                Card(BCardEffect.AllElementalDamageReducedChance, 20, 15),
                Card(BCardEffect.FireAttackDamageIncreasedChance, 5, 10));

            CollectionAssert.AreEqual(new[] { new ChanceDamage(5, 10, ChanceDamageScope.ElementalHit, 1) }, stats.ChanceDamage?.ToArray());
            CollectionAssert.AreEqual(new[] { new ElementalDamageTaken(10, 30, 2), new ElementalDamageTaken(20, -15) },
                stats.ElementalDamageTaken?.ToArray());
        }

        [TestMethod]
        public void ALoaAddsDamageOnAnyHitWhenItsChanceRolls()
        {
            var stats = StatsWith(0,
                Card(BCardEffect.LionLoaDamageChance, 10, 50),
                Card(BCardEffect.BearLoaDamageChance, 20, 50));

            CollectionAssert.AreEqual(new[] { new ChanceDamage(10, 50), new ChanceDamage(20, 50) }, stats.ChanceDamage?.ToArray());
        }

        [TestMethod]
        public void AHigherLevelMonsterChanceKeepsItsCondition()
        {
            var stats = StatsWith(0,
                Card(BCardEffect.IncreaseDamageVsHigherLevelMonster, 10, 30),
                Card(BCardEffect.DecreaseDamageVsHigherLevelMonster, 20, 15));

            CollectionAssert.AreEqual(new[]
            {
                new ChanceDamage(10, 30, ChanceDamageScope.MonsterOfSameOrHigherLevel),
                new ChanceDamage(20, -15, ChanceDamageScope.MonsterOfHigherLevel),
            }, stats.ChanceDamage?.ToArray());
        }

        [TestMethod]
        public void AnElementalDamageTakenChanceKeepsItsElement()
        {
            var stats = StatsWith(0, Card(BCardEffect.ShadowDamageTakenReducedChance, 10, 30));

            CollectionAssert.AreEqual(new[] { new ChanceDamageTaken(10, -30, null, 4) }, stats.ChanceDamageTaken?.ToArray());
        }

        [TestMethod]
        public void IgnoredDefenceAndReducedCriticalDamageKeepTheirChances()
        {
            var stats = StatsWith(0,
                Card(BCardEffect.StealBuffIgnoreDefenceChance, 10, 30),
                Card(BCardEffect.StealBuffReduceCriticalReceivedChance, 20, 50));

            CollectionAssert.AreEqual(new[] { new ChanceDamage(10, 30) }, stats.DefenceIgnoredChance?.ToArray());
            CollectionAssert.AreEqual(new[] { new ChanceDamage(20, -50) }, stats.CriticalDamageReceivedChance?.ToArray());
        }

        [TestMethod]
        public void DamageToMonstersCardsAddUp()
        {
            var stats = StatsWith(0,
                Card(BCardEffect.TargetDamageToMonstersIncreased, 10),
                Card(BCardEffect.IncreaseDamageToMonsters, 5),
                Card(BCardEffect.DecreaseDamageToMonsters, 3));

            Assert.AreEqual(12, stats.MonsterDamagePercent);
        }

        private static SkillInfo Skill(byte element) => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
            TargetType: 0, Element: element, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private static readonly CombatStats Attacker = new()
        {
            Level = 1,
            Class = CharacterClassType.Mage,
            MinHit = 1001,
            MaxHit = 1001,
        };

        private int Hit(CombatStats attacker, CombatStats defender, byte element = 0) =>
            World.Create<DamageCalculator>().Calculate(attacker, defender, Skill(element)).Damage;

        private static readonly CombatStats Monster = new() { Level = 1, IsMonster = true };

        [TestMethod]
        public void AnElementalChanceRaisesAHitOfItsElement()
        {
            var fire = Attacker with { Element = 1 };
            var plain = Hit(fire, Monster, element: 1);

            Assert.AreEqual(plain * 130 / 100,
                Hit(fire with { ChanceDamage = [new ChanceDamage(100, 30, ChanceDamageScope.ElementalHit, 1)] }, Monster, element: 1));
        }

        [TestMethod]
        public void AnElementalChanceLeavesAHitOfAnotherElementAlone()
        {
            var fire = Attacker with { Element = 1 };

            Assert.AreEqual(Hit(fire, Monster, element: 1),
                Hit(fire with { ChanceDamage = [new ChanceDamage(100, 30, ChanceDamageScope.ElementalHit, 2)] }, Monster, element: 1));
        }

        [TestMethod]
        public void AnAllElementsChanceLeavesANeutralHitAlone()
        {
            Assert.AreEqual(Hit(Attacker, Monster),
                Hit(Attacker with { ChanceDamage = [new ChanceDamage(100, 30, ChanceDamageScope.ElementalHit)] }, Monster));
        }

        [TestMethod]
        public void AnElementalDamageTakenChanceOnlyWorksAgainstItsElement()
        {
            var dark = Attacker with { Element = 4 };
            var fire = Attacker with { Element = 1 };
            var shielded = Monster with { ChanceDamageTaken = [new ChanceDamageTaken(100, -50, null, 4)] };

            Assert.AreEqual(Hit(dark, Monster, element: 4) / 2, Hit(dark, shielded, element: 4));
            Assert.AreEqual(Hit(fire, Monster, element: 1), Hit(fire, shielded, element: 1));
        }

        [TestMethod]
        [DataRow(BCardEffect.AllElementalDamageReducedChance, 50)]
        [DataRow(BCardEffect.FireDamageReducedChance, 50)]
        [DataRow(BCardEffect.AllElementalDamageIncreasedChance, 150)]
        [DataRow(BCardEffect.WaterDamageReducedChance, 100)]
        public void AnElementalShieldChangesOnlyTheElementalShareOfAHitOnItsBearer(BCardEffect effect, int keptPercent)
        {
            var fire = Attacker with { Element = 1, ElementRate = 50 };
            var bearer = Monster with { ElementalDamageTaken = StatsWith(0, Card(effect, 100, 50)).ElementalDamageTaken };
            var physical = Hit(Attacker, Monster);
            var elemental = Hit(fire, Monster, element: 1) - physical;

            Assert.IsGreaterThan(0, elemental);
            Assert.AreEqual(physical + elemental * keptPercent / 100, Hit(fire, bearer, element: 1));
            Assert.AreEqual(physical, Hit(Attacker, bearer));
        }

        [TestMethod]
        public void AnElementalShieldWeakensAPlayersHitButNotItsBearersOwn()
        {
            var fire = Attacker with { IsPlayer = true, Element = 1, ElementRate = 50 };
            var shield = StatsWith(0, Card(BCardEffect.AllElementalDamageReducedChance, 100, 50)).ElementalDamageTaken;
            var physical = Hit(fire with { Element = 0 }, Monster);
            var elemental = Hit(fire, Monster, element: 1) - physical;

            Assert.IsGreaterThan(0, elemental);
            Assert.AreEqual(physical + elemental / 2, Hit(fire, Monster with { ElementalDamageTaken = shield }, element: 1));
            Assert.AreEqual(physical + elemental, Hit(fire with { ElementalDamageTaken = shield }, Monster, element: 1));
        }

        [TestMethod]
        public void AHigherLevelMonsterChanceNeedsAMonsterAtLeastTheAttackersLevel()
        {
            var bold = Attacker with { Level = 5, ChanceDamage = [new ChanceDamage(100, 30, ChanceDamageScope.MonsterOfSameOrHigherLevel)] };
            var plain = Attacker with { Level = 5 };

            Assert.AreEqual(Hit(plain, Monster with { Level = 5 }) * 130 / 100, Hit(bold, Monster with { Level = 5 }));
            Assert.AreEqual(Hit(plain, Monster with { Level = 4 }), Hit(bold, Monster with { Level = 4 }));
            Assert.AreEqual(Hit(plain, new CombatStats { Level = 5 }), Hit(bold, new CombatStats { Level = 5 }));
        }

        [TestMethod]
        public void IgnoredDefenceTakesItsShareOffTheTargetsDefence()
        {
            var armoured = Monster with { Defence = 500 };

            Assert.AreEqual(Hit(Attacker, armoured) + 250,
                Hit(Attacker with { DefenceIgnoredChance = [new ChanceDamage(100, 50)] }, armoured));
            Assert.AreEqual(Hit(Attacker, armoured),
                Hit(Attacker with { DefenceIgnoredChance = [new ChanceDamage(10, 50)] }, armoured));
        }

        [TestMethod]
        public void ASkillLetThroughByFuelIgnoresAShareOfTheDefence()
        {
            var armoured = Monster with { Defence = 500 };

            Assert.AreEqual(Hit(Attacker, armoured) + 100,
                World.Create<DamageCalculator>().Calculate(Attacker, armoured, Skill(0) with { DefenceIgnoredPercent = 20 }).Damage);
        }

        [TestMethod]
        public void DamageToMonstersSkipsAnythingElse()
        {
            var hunter = Attacker with { MonsterDamagePercent = 10 };

            Assert.AreEqual(Hit(Attacker, Monster) * 110 / 100, Hit(hunter, Monster));
            Assert.AreEqual(Hit(Attacker, new CombatStats { Level = 1 }), Hit(hunter, new CombatStats { Level = 1 }));
        }

        [TestMethod]
        public void AnElementPercentScalesOnlyTheElementalShare()
        {
            var fire = Attacker with { Element = 1, ElementRate = 100 };
            var neutral = Hit(Attacker, Monster);
            var elemental = Hit(fire, Monster, element: 1) - neutral;

            Assert.IsTrue(elemental > 0);
            Assert.AreEqual(neutral + elemental * 2, Hit(fire with { ElementPercent = 100 }, Monster, element: 1));
        }

        [TestMethod]
        public void AReducedCriticalChanceShrinksTheCriticalBonus()
        {
            var critical = Attacker with { CriticalChanceOverride = 100, CriticalRate = 100 };
            var plain = Hit(Attacker, Monster);

            Assert.AreEqual(plain * 2, Hit(critical, Monster));
            Assert.AreEqual(plain * 3 / 2,
                Hit(critical, Monster with { CriticalDamageReceivedChance = [new ChanceDamage(100, -50)] }));
        }
    }
}
