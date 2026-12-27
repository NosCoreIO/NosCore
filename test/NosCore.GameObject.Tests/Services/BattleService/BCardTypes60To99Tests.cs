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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BCardTypes60To99Tests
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
            entity.SetupGet(e => e.NpcMonster).Returns(new NpcMonsterDto { CloseDefence = 200, DamageMinimum = 100, DamageMaximum = 100 });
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

        private static readonly SkillInfo Skill = new(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0,
            Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0, Element: 0,
            MpCost: 0, BCards: Array.Empty<BCardDto>());

        private DamageCalculator Calculator()
        {
            World.Random.Setup(r => r.NextDouble()).Returns(0.99);
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(0);
            return World.Create<DamageCalculator>();
        }

        private static readonly CombatStats Attacker = new() { Level = 50, MinHit = 1000, MaxHit = 1000, HitRate = 5000, Morale = 50, IsPlayer = true };

        [TestMethod]
        public void LowHpDamageReductionStartsBelowTheThreshold()
        {
            var card = Card(BCardEffect.TeamArenaBuffLowHpDamageReduction, 30, 25);

            Assert.AreEqual(0, StatsWith(300, card).DamageTakenPercent);
            Assert.AreEqual(-25, StatsWith(299, card).DamageTakenPercent);
        }

        [TestMethod]
        public void LowHpAttackBonusStartsBelowTheThreshold()
        {
            var card = Card(BCardEffect.TeamArenaBuffLowHpAttackBonus, 30, 50);

            Assert.AreEqual(0, StatsWith(1000, card).AttackPercent.Melee);
            Assert.AreEqual(50, StatsWith(200, card).AttackPercent.Melee);
        }

        [TestMethod]
        public void EachDebuffRaisesAttackAndDefence()
        {
            var card = Buff(BuffType.Good, Card(BCardEffect.AttackAndDefencePerDebuff, 10));

            Assert.AreEqual(0, StatsOf(1000, [card]).AttackPercent.Melee);
            var cursed = StatsOf(1000, [card, Buff(BuffType.Bad), Buff(BuffType.Bad)]);
            Assert.AreEqual(20, cursed.AttackPercent.Melee);
            Assert.AreEqual(240, cursed.Defence);
        }

        [TestMethod]
        public void AHideCardMarksTheEntityHidden()
        {
            Assert.IsFalse(StatsWith(1000).IsHidden);
            Assert.IsTrue(StatsWith(1000, Card(BCardEffect.SpecialActionsHide, 0)).IsHidden);
        }

        // A dark monster's fire skill: 1000 attack at a rate of 30 is 330 of fire.
        [TestMethod]
        [DataRow(BCardEffect.ElementAllDecreased, 130, 200)]
        [DataRow(BCardEffect.ElementFireDecreased, 130, 200)]
        [DataRow(BCardEffect.ElementDarkDecreased, 100, 330)]
        [DataRow(BCardEffect.ElementPercentageDecreaseAllElements, 50, 165)]
        [DataRow(BCardEffect.ElementPercentageIncreaseFireElement, 20, 396)]
        [DataRow(BCardEffect.ElementPercentageDecreaseShadowElement, 50, 330)]
        public void ACardOnTheElementOfAMonstersSkillCountsThoughTheMonsterHasAnother(BCardEffect effect, int points, int expected)
        {
            Assert.AreEqual(expected, ElementalShare(StatsWith(1000, Card(effect, points)), 4, 1));
        }

        [TestMethod]
        [DataRow((byte)1, (byte)4, 0)]
        [DataRow((byte)4, (byte)1, 330)]
        public void ACardThatTakesTheShadowAwayStopsOnlyTheShadowSkillsOfAMonster(byte monsterElement, byte skillElement, int expected)
        {
            Assert.AreEqual(expected,
                ElementalShare(StatsWith(1000, Card(BCardEffect.NoCharacteristicValueDarkElementNullified, 0)), monsterElement, skillElement));
        }

        private int ElementalShare(CombatStats held, byte monsterElement, byte skillElement)
        {
            var monster = Attacker with { IsPlayer = false, IsMonster = true, Element = monsterElement, ElementBoosts = held.ElementBoosts };
            var target = new CombatStats { Level = 50, Morale = 50, IsNpc = true };
            var skill = Skill with { Element = skillElement };
            return Calculator().Calculate(monster with { ElementRate = 30 }, target, skill).Damage
                - Calculator().Calculate(monster, target, Skill with { Element = 0 }).Damage;
        }

        private static BuffInstance Leveled(BuffType type, byte level) => Buff(type) with { Level = level };

        [TestMethod]
        public void ASkillDealsFlatDamagePerDebuffAboveItsLevelUpToTheCap()
        {
            var skill = Skill with
            {
                BCards = [Card(BCardEffect.DamagePerDebuffStack, 1500, 9000), Card(BCardEffect.HideBarrelSkillOnlyEnemiesWithDebuffsAbove, 1)],
            };
            var target = new CombatStats { Buffs = [Leveled(BuffType.Bad, 1), Leveled(BuffType.Bad, 3), Leveled(BuffType.Bad, 5), Leveled(BuffType.Good, 5)] };

            Assert.AreEqual(3000, DamageModifiers.BuffStackDamage(skill, target));
            Assert.AreEqual(9000, DamageModifiers.BuffStackDamage(skill, target with { Buffs = Enumerable.Repeat(Leveled(BuffType.Bad, 4), 8).ToList() }));
            Assert.AreEqual(0, DamageModifiers.BuffStackDamage(Skill, target));
        }

        [TestMethod]
        [DataRow(BCardEffect.ArmourPiercingPierceArmour, 25)]
        [DataRow(BCardEffect.ArmourPiercingPierceArmourThoroughly, 25)]
        [DataRow(BCardEffect.AttackPowerAllAttacksDecreased, 0)]
        public void APinpointAttackHitsPiercedArmourHarder(BCardEffect held, int percent)
        {
            var skill = Skill with { BCards = [Card(BCardEffect.ArmourPiercingCountsAsPinpoint, 25)] };
            var target = new CombatStats { Buffs = [Buff(BuffType.Bad) with { BCards = [Card(held, 0)] }] };

            Assert.AreEqual(percent, DamageModifiers.PinpointPercent(skill, target));
            Assert.AreEqual(0, DamageModifiers.PinpointPercent(Skill, target));
        }

        [TestMethod]
        public void ASkillDealsFlatDamagePerGoodCardTheTargetBears()
        {
            var skill = Skill with { BCards = [Card(BCardEffect.DamagePerBuffStack, 100, 1000)] };
            var target = new CombatStats { Buffs = [Leveled(BuffType.Good, 0), Leveled(BuffType.Good, 2), Leveled(BuffType.Bad, 2)] };

            Assert.AreEqual(200, DamageModifiers.BuffStackDamage(skill, target));
        }

        [TestMethod]
        public void TheTargetsCardsReachItsCombatStats()
        {
            var stats = StatsOf(1000, [Leveled(BuffType.Bad, 3)]);

            Assert.AreEqual(1, stats.Buffs?.Count);
        }

        [TestMethod]
        public void HitsOnAHiddenTargetGainTheFlatBonus()
        {
            var calculator = Calculator();
            var attacker = Attacker with { HiddenTargetDamage = 300 };
            var target = new CombatStats { Level = 50 };

            var plain = calculator.Calculate(attacker, target, Skill).Damage;

            Assert.AreEqual(plain + 300, calculator.Calculate(attacker, target with { IsHidden = true }, Skill).Damage);
        }

        [TestMethod]
        public void HitsFromHidingChangeByTheDefendersPercent()
        {
            var calculator = Calculator();
            var defender = new CombatStats { Level = 50, HiddenAttackerDamageTakenPercent = -40 };

            var plain = calculator.Calculate(Attacker, defender, Skill).Damage;

            Assert.AreEqual(plain * 60 / 100, calculator.Calculate(Attacker, defender, Skill with { FromHiding = true }).Damage);
        }

        [TestMethod]
        public void HiddenCardsFoldIntoTheStats()
        {
            Assert.AreEqual(200, StatsWith(1000, Card(BCardEffect.IncreaseDamageVsHidden, 200)).HiddenTargetDamage);
            Assert.AreEqual(15, StatsWith(1000, Card(BCardEffect.IncreaseDamageFromHidden, 15)).HiddenAttackerDamageTakenPercent);
            Assert.AreEqual(-15, StatsWith(1000, Card(BCardEffect.DecreaseDamageFromHidden, 15)).HiddenAttackerDamageTakenPercent);
        }
    
        [TestMethod]
        public void ASkillBonusCardNamesItsSkill()
        {
            var stats = StatsWith(1000, Card(BCardEffect.AbsorptionAndPowerSkillDamageIncreasedSkill, 45, 1236),
                Card(BCardEffect.AbsorptionAndPowerSkillCriticalIncreasedSkill, 20, 1236));

            CollectionAssert.AreEqual(new[] { new SkillBonus(1236, 45, 0), new SkillBonus(1236, 0, 20) }, stats.SkillBonuses?.ToArray());
        }

        [TestMethod]
        public void ASkillPenaltyCardLowersItsSkill()
        {
            var stats = StatsWith(1000, Card(BCardEffect.AbsorptionAndPowerSkillDamageDecreasedSkill, 30, 1236),
                Card(BCardEffect.AbsorptionAndPowerSkillCriticalDecreasedSkill, 10, 1236));

            CollectionAssert.AreEqual(new[] { new SkillBonus(1236, -30, 0), new SkillBonus(1236, 0, -10) }, stats.SkillBonuses?.ToArray());
        }

        [TestMethod]
        public void OnlyTheNamedSkillGainsTheBonus()
        {
            var stats = Attacker with { CriticalChance = 5, SkillBonuses = [new SkillBonus(1236, 45, 20)] };

            var named = BattleStatsProvider.ForSkill(stats, Skill with { SkillVnum = 1236 });
            var other = BattleStatsProvider.ForSkill(stats, Skill);

            Assert.AreEqual(45, named.DamageDealtPercent);
            Assert.AreEqual(25, named.CriticalChance);
            Assert.AreEqual(0, other.DamageDealtPercent);
            Assert.AreEqual(5, other.CriticalChance);
        }
    
        [TestMethod]
        public void RaceCardsNameOneSubtype()
        {
            var stats = StatsWith(1000, Card(BCardEffect.IncreaseDamageToLowLevelAnimal, 3), Card(BCardEffect.IncreaseDamageToCatsie, 2));

            CollectionAssert.AreEqual(new[] { new RaceDamage(MonsterRace.LowLevel, (byte)MonsterRaceType.Animal, 3), new RaceDamage(MonsterRace.Furry, (byte)FurryRaceType.Catsy, 2) },
                stats.RaceDamage?.ToArray());
        }

        [TestMethod]
        public void ARaceCardOnlyCountsAgainstItsSubtype()
        {
            var calculator = Calculator();
            var attacker = Attacker with { RaceDamage = [new RaceDamage(MonsterRace.Furry, (byte)FurryRaceType.Kovolt, 10)] };
            var kovolt = new CombatStats { Level = 50, Race = MonsterRace.Furry, RaceType = (byte)FurryRaceType.Kovolt };

            var plain = calculator.Calculate(Attacker, kovolt, Skill).Damage;

            Assert.AreEqual(plain * 110 / 100, calculator.Calculate(attacker, kovolt, Skill).Damage);
            Assert.AreEqual(plain, calculator.Calculate(attacker, kovolt with { RaceType = (byte)FurryRaceType.Catsy }, Skill).Damage);
        }
    
        [TestMethod]
        public void TheFairyExperienceBonusScalesTheFairysShare()
        {
            Assert.AreEqual(2, new ExperienceBonus(0, 0, 0, 0, FairyExperience: 100).ApplyToFairyExperience(1));
            Assert.AreEqual(0, new ExperienceBonus(0, 0, 0, 0, NoExperience: true, FairyExperience: 100).ApplyToFairyExperience(1));
        }
    
        [TestMethod]
        public void EachCellToTheTargetAddsTheDistanceBonus()
        {
            var calculator = Calculator();
            var near = Attacker with { TargetDistance = 0 };

            var plain = calculator.Calculate(near, new CombatStats { Level = 50, Morale = 50 }, Skill).Damage;
            var far = calculator.Calculate(Attacker with { TargetDistance = 5, DamagePerCellPercent = 3 }, new CombatStats { Level = 50, Morale = 50 }, Skill).Damage;

            Assert.AreEqual(plain * 115 / 100, far);
            Assert.AreEqual(3, StatsWith(1000, Card(BCardEffect.HideBarrelSkillDamageByDistanceIncreased, 3)).DamagePerCellPercent);
        }

        [TestMethod]
        public void ASkillsOwnDistanceCardCountsForItsHit()
        {
            var skill = Skill with { BCards = [Card(BCardEffect.HideBarrelSkillDamageByDistanceIncreased, 5)] };

            Assert.AreEqual(5, BattleStatsProvider.ForSkill(Attacker, skill).DamagePerCellPercent);
        }

        [TestMethod]
        public async Task TheFairyElementCardNeedsItsPartnerCard()
        {
            var character = (await World.CreateSessionAsync()).Character;
            var hyperGravity = Buff(BuffType.Good, Card(BCardEffect.AbsorbedSpiritFairyElementWhenActive, 10, 1469));
            var equilibrium = new BuffInstance(1469, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, []);
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with { FairyWorn = true });

            int ElementRateWith(params BuffInstance[] buffs)
            {
                var buffService = new Mock<IBuffService>();
                buffService.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(buffs.ToList());
                return BattleStats.Provider(buffService.Object, equipment.Object).GetStats(character).ElementRate;
            }

            Assert.AreEqual(ElementRateWith(hyperGravity) + 10, ElementRateWith(hyperGravity, equilibrium));
        }
    
        [TestMethod]
        public void SecondBasicAttackCardsAddTheirChancesAndKeepTheLargestShare()
        {
            var stats = StatsWith(1000, Card(BCardEffect.TeamArenaBuffSecondBasicAttackChance, 10, 50),
                Card(BCardEffect.TeamArenaBuffSecondBasicAttackChance, 5, 40));

            Assert.AreEqual(15, stats.SecondBasicAttackChance);
            Assert.AreEqual(50, stats.SecondBasicAttackPercent);
        }
    }
}
