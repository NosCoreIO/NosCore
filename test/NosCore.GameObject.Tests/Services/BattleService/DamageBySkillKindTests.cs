//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageBySkillKindTests
    {
        private static readonly SkillInfo MeleeSkill = new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private static readonly SkillInfo RangedSkill = MeleeSkill with { Type = 1 };

        private static readonly SkillInfo MagicSkill = MeleeSkill with { Type = 2 };

        private static CombatStats Neutral() => new(
            Level: 10, Class: CharacterClassType.Adventurer, Morale: 10,
            MinHit: 10, MaxHit: 10, HitRate: 999, CriticalChance: 0, CriticalRate: 0, MeleeUpgrade: 0,
            MinDistance: 10, MaxDistance: 10, DistanceRate: 999, DistanceCriticalChance: 0, DistanceCriticalRate: 0, RangedUpgrade: 0,
            Element: 0, ElementRate: 0, ElementRateSp: 0,
            Defence: 0, DistanceDefence: 0, MagicDefence: 0,
            DefenceDodge: 0, DistanceDefenceDodge: 0, DefenceUpgrade: 0,
            FireResistance: 0, WaterResistance: 0, LightResistance: 0, DarkResistance: 0);

        private static CombatStats Target() => Neutral() with { Level = 10, Morale = 10 };

        private static CombatStats Player(CharacterClassType cls) => Neutral() with
        {
            IsPlayer = true, Class = cls,
            MinHit = 200, MaxHit = 200, WeaponMinHit = 0, WeaponMaxHit = 0,
            MinDistance = 200, MaxDistance = 200,
            MinMagic = 200, MaxMagic = 200,
        };

        private static int Hit(CombatStats attacker, CombatStats defender, SkillInfo skill)
        {
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(1.0);
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns<int, int>((lo, _) => lo);
            return TestDamageCalculator.With(random.Object).Calculate(attacker, defender, skill).Damage;
        }

        private static SkillInfo WithCard(SkillInfo skill, BCardEffect effect, int value) => skill with
        {
            BCards = new[] { new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = value } },
        };

        [TestMethod]
        [DataRow((byte)0, true)]
        [DataRow((byte)1, true)]
        [DataRow((byte)3, true)]
        [DataRow((byte)2, false)]
        public void AnAttackerWhoCannotHitMissesWithAllButMagic(byte skillType, bool misses)
        {
            var blinded = Player(CharacterClassType.Swordsman) with { PhysicalAttacksMiss = true, GuaranteedHitChance = 100 };

            Assert.AreEqual(misses, Hit(blinded, Target(), MeleeSkill with { Type = skillType }) == 0);
        }

        [TestMethod]
        public void InternalInjuryRaisesFollowUpSkillsOnly()
        {
            var injured = Target() with { ComboDamageTakenPercent = 20 };
            var player = Player(CharacterClassType.Swordsman);
            var followUp = MeleeSkill with { IsFollowUp = true };

            Assert.AreEqual(Hit(player, Target(), followUp) * 120 / 100, Hit(player, injured, followUp));
            Assert.AreEqual(Hit(player, Target(), MeleeSkill), Hit(player, injured, MeleeSkill));
        }

        [TestMethod]
        public void AMonsterAheadOnUpgradesHitsHarderByTheUpgradeBonus()
        {
            var monster = Neutral() with { MinHit = 100, MaxHit = 100, MeleeUpgrade = 3 };
            var bonus = new UpgradeBonusService().GetUpgradeBonus(3);

            Assert.AreEqual(100 + (int)(100 * bonus), Hit(monster, Target(), MeleeSkill));
            Assert.AreEqual(100, Hit(monster with { MeleeUpgrade = 0 }, Target(), MeleeSkill));
        }

        [TestMethod]
        [DataRow(AttackKind.Melee, (byte)0, 1000)]
        [DataRow(AttackKind.Melee, (byte)1, 300)]
        [DataRow(AttackKind.Melee, (byte)2, 300)]
        [DataRow(AttackKind.Magical, (byte)0, 300)]
        [DataRow(AttackKind.Magical, (byte)2, 1000)]
        [DataRow(null, (byte)2, 1000)]
        public void AMonstersSkillOfAnotherKindUsesThirtyPercentOfItsAttack(AttackKind? own, byte skillType, int expected)
        {
            var monster = Neutral() with { MinHit = 1000, MaxHit = 1000, MinDistance = 1000, MaxDistance = 1000, OwnAttackKind = own, NoCloseRangePenalty = true };

            Assert.AreEqual(expected, Hit(monster, Target(), MeleeSkill with { Type = skillType }));
        }

        // A dark monster's fire skill against a target with 20 fire and 50 dark resistance.
        [TestMethod]
        [DataRow((byte)1, 200, 100 + 48 + 160)]
        [DataRow((byte)1, 0, 100 + 48)]
        [DataRow((byte)2, 200, 100 + 60)]
        public void AMonstersSkillOfAnotherElementHitsWithItsOwnElementAtTheMonstersRate(byte skillElement, int firePoints, int expected)
        {
            var monster = Neutral() with { MinHit = 100, MaxHit = 100, IsMonster = true, Element = 4, ElementRate = 30, ElementalAttack = 70 };
            var target = Target() with { FireResistance = 20, DarkResistance = 50, IsNpc = true };

            Assert.AreEqual(expected, Hit(monster, target, WithCard(MeleeSkill with { Element = skillElement }, BCardEffect.ElementFireIncreased, firePoints)));
        }

        [TestMethod]
        public void ASkillsOwnAttackIsNotCutWhenItsKindDiffers()
        {
            var monster = Neutral() with { MinHit = 1000, MaxHit = 1000, OwnAttackKind = AttackKind.Melee };

            Assert.AreEqual(500, Hit(monster, Target(), WithCard(MagicSkill, BCardEffect.AttackPowerAllAttacksIncreased, 200)));
        }

        [TestMethod]
        [DataRow(true, false, true, 60, 820)]
        [DataRow(true, false, true, 40, 1000)]
        [DataRow(false, true, true, 60, 820)]
        [DataRow(false, true, true, 40, 1000)]
        [DataRow(false, false, true, 60, 1000)]
        [DataRow(true, false, false, 60, 1000)]
        public void AMonstersLevelProtectsItFromMatesAndAlliedNpcs(bool isMate, bool isNpc, bool againstMonster, int level, int expected)
        {
            var attacker = Neutral() with { MinHit = 1000, MaxHit = 1000, Morale = level, IsMate = isMate, IsNpc = isNpc };
            var target = Target() with { Level = level, Morale = level, IsMonster = againstMonster };

            Assert.AreEqual(expected, Hit(attacker, target, MeleeSkill));
        }

        [TestMethod]
        [DataRow(true, false, false)]
        [DataRow(false, true, false)]
        [DataRow(false, false, true)]
        public void ABlowTheMonstersLevelSoaksUpDoesExactlyOne(bool isPlayer, bool isMate, bool isNpc)
        {
            var attacker = Neutral() with { MinHit = 100, MaxHit = 100, Morale = 60, IsPlayer = isPlayer, IsMate = isMate, IsNpc = isNpc };
            var target = Target() with { Level = 60, Morale = 60, IsMonster = true };
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(1.0);
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns<int, int>((_, hi) => hi - 1);

            Assert.AreEqual(1, TestDamageCalculator.With(random.Object).Calculate(attacker, target, MeleeSkill).Damage);
        }

        [TestMethod]
        [DataRow(true, 150)]
        [DataRow(false, 100)]
        public void APetsCriticalHitRollsTheUpperHalfOfItsAttack(bool isMate, int expected)
        {
            var attacker = Neutral() with { MinHit = 100, MaxHit = 200, CriticalChance = 100, IsMate = isMate };

            Assert.AreEqual(expected, Hit(attacker, Target() with { IsMonster = true }, MeleeSkill));
        }

        [TestMethod]
        [DataRow(true, 80, 1250)]
        [DataRow(true, 40, 850)]
        [DataRow(false, 80, 850)]
        public void AMonstersBlowOnAMateMeetsItsDefenceAndAddsTheMonstersLevel(bool isMonster, int level, int expected)
        {
            var attacker = Neutral() with { MinHit = 1000, MaxHit = 1000, Level = (byte)level, Morale = level, IsMonster = isMonster };
            var target = Target() with { Defence = 150, Level = (byte)level, Morale = level, IsMate = true };

            Assert.AreEqual(expected, Hit(attacker, target, MeleeSkill));
        }

        [TestMethod]
        public void WhatTheTargetTakesLessAlsoCutsTheFlatAmountOfTheMonstersLevel()
        {
            var attacker = Neutral() with { MinHit = 1000, MaxHit = 1000, Level = 80, Morale = 80, IsMonster = true };
            var target = Target() with { Level = 80, Morale = 80, IsPlayer = true, DamageTakenPercent = -20 };

            Assert.AreEqual(1120, Hit(attacker, target, MeleeSkill));
        }

        [TestMethod]
        [DataRow(-20, 1200)]
        [DataRow(20, 1600)]
        public void ADamageTakenCardLeavesTheMonstersLevelAndTheElementAlone(int percent, int expected)
        {
            var attacker = Neutral() with { MinHit = 1000, MaxHit = 1000, Level = 80, Morale = 80, IsMonster = true };
            var target = Target() with
            {
                Level = 80, Morale = 80, IsPlayer = true, PhysicalDamageTakenPercent = new AttackByKind(percent, percent, percent),
            };

            Assert.AreEqual(expected, Hit(attacker, target, MeleeSkill));
        }

        [TestMethod]
        public void ADamageTakenCardAddsTheSameToACriticalHitAsToANormalOne()
        {
            var attacker = Player(CharacterClassType.Swordsman) with { CriticalRate = 100 };
            var injured = Target() with { PhysicalDamageTakenPercent = new AttackByKind(20, 0, 0) };
            var critical = attacker with { CriticalChanceOverride = 100 };

            var added = Hit(attacker, injured, MeleeSkill) - Hit(attacker, Target(), MeleeSkill);

            Assert.IsTrue(added > 0);
            Assert.AreEqual(added, Hit(critical, injured, MeleeSkill) - Hit(critical, Target(), MeleeSkill));
            Assert.AreEqual(Hit(attacker, Target(), RangedSkill), Hit(attacker, injured, RangedSkill));
        }

        [TestMethod]
        public void AMonsterLevelWithTheArmourGetsNoUpgradeBonus()
        {
            var monster = Neutral() with { MinHit = 100, MaxHit = 100, MeleeUpgrade = 3 };

            Assert.AreEqual(100, Hit(monster, Target() with { DefenceUpgrade = 3 }, MeleeSkill));
        }

        [TestMethod]
        [DataRow(BCardEffect.AttackPowerAllAttacksIncreased, 0, 20)]
        [DataRow(BCardEffect.AttackPowerAllAttacksDecreased, 0, -20)]
        [DataRow(BCardEffect.AttackPowerAllAttacksIncreased, 1, 20)]
        [DataRow(BCardEffect.AttackPowerAllAttacksDecreased, 2, -20)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksIncreased, 0, 20)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksDecreased, 0, -20)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksIncreased, 1, 0)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksDecreased, 2, 0)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksIncreased, 1, 20)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksDecreased, 1, -20)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksIncreased, 0, 0)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksDecreased, 2, 0)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksIncreased, 2, 20)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksDecreased, 2, -20)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksIncreased, 0, 0)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksDecreased, 1, 0)]
        public void ASkillsAttackCardCountsOnlyForItsOwnKindOfAttack(BCardEffect effect, int skillType, int expected)
        {
            var (attacker, skill) = skillType switch
            {
                1 => (Player(CharacterClassType.Archer), RangedSkill),
                2 => (Player(CharacterClassType.Mage), MagicSkill),
                _ => (Player(CharacterClassType.Swordsman), MeleeSkill),
            };

            var plain = Hit(attacker, Target(), skill);
            var carded = Hit(attacker, Target(), WithCard(skill, effect, 20));

            Assert.AreEqual(expected, carded - plain);
        }

        [TestMethod]
        public void ALevelScaledSkillAttackCardGrowsWithTheCastersLevel()
        {
            var attacker = Player(CharacterClassType.Swordsman) with { Level = 30, Morale = 30 };
            var skill = MeleeSkill with
            {
                BCards = new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.AttackPowerAllAttacksIncreased.Type(),
                        SubType = BCardEffect.AttackPowerAllAttacksIncreased.SubType(),
                        FirstData = 2, IsLevelScaled = true,
                    },
                },
            };

            Assert.AreEqual(60, Hit(attacker, Target(), skill) - Hit(attacker, Target(), MeleeSkill));
        }

        [TestMethod]
        [DataRow((byte)0, CharacterClassType.Swordsman, AttackKind.Melee)]
        [DataRow((byte)0, CharacterClassType.Mage, AttackKind.Melee)]
        [DataRow((byte)1, CharacterClassType.Swordsman, AttackKind.Ranged)]
        [DataRow((byte)2, CharacterClassType.Archer, AttackKind.Magical)]
        [DataRow((byte)3, CharacterClassType.Archer, AttackKind.Ranged)]
        [DataRow((byte)3, CharacterClassType.Mage, AttackKind.Magical)]
        [DataRow((byte)3, CharacterClassType.Swordsman, AttackKind.Melee)]
        [DataRow((byte)3, CharacterClassType.Adventurer, AttackKind.Melee)]
        [DataRow((byte)5, CharacterClassType.Archer, AttackKind.Ranged)]
        [DataRow((byte)5, CharacterClassType.Mage, AttackKind.Magical)]
        [DataRow((byte)5, CharacterClassType.MartialArtist, AttackKind.Melee)]
        [DataRow((byte)4, CharacterClassType.Mage, AttackKind.Melee)]
        public void ASkillsTypeAndTheCastersClassPickTheKindOfAttack(byte skillType, CharacterClassType cls, AttackKind expected)
        {
            Assert.AreEqual(expected, DamageCalculator.KindOf(skillType, cls));
        }

        [TestMethod]
        [DataRow((byte)3)]
        [DataRow((byte)5)]
        public void AnArchersClassSkillMeetsTheRangedDefence(byte skillType)
        {
            var archer = Player(CharacterClassType.Archer);
            var skill = MeleeSkill with { Type = skillType };

            var plain = Hit(archer, Target(), skill);

            Assert.AreEqual(plain - 50, Hit(archer, Target() with { DistanceDefence = 50 }, skill));
            Assert.AreEqual(plain, Hit(archer, Target() with { Defence = 50, MagicDefence = 50 }, skill));
        }

        [TestMethod]
        [DataRow((byte)3)]
        [DataRow((byte)5)]
        public void AMagesClassSkillMeetsTheMagicDefence(byte skillType)
        {
            var mage = Player(CharacterClassType.Mage);
            var skill = MeleeSkill with { Type = skillType };

            var plain = Hit(mage, Target(), skill);

            Assert.AreEqual(plain - 50, Hit(mage, Target() with { MagicDefence = 50 }, skill));
            Assert.AreEqual(plain, Hit(mage, Target() with { Defence = 50, DistanceDefence = 50 }, skill));
        }

        [TestMethod]
        [DataRow((byte)3)]
        [DataRow((byte)5)]
        public void AnyOtherClassSkillMeetsTheCloseDefence(byte skillType)
        {
            var swordsman = Player(CharacterClassType.Swordsman);
            var skill = MeleeSkill with { Type = skillType };

            var plain = Hit(swordsman, Target(), skill);

            Assert.AreEqual(plain - 50, Hit(swordsman, Target() with { Defence = 50 }, skill));
            Assert.AreEqual(plain, Hit(swordsman, Target() with { DistanceDefence = 50, MagicDefence = 50 }, skill));
        }

        [TestMethod]
        public void AMagesClassSkillCannotBeDodged()
        {
            var mage = Player(CharacterClassType.Mage) with { HitRate = 0 };
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(0.0);
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns<int, int>((lo, _) => lo);

            var result = TestDamageCalculator.With(random.Object)
                .Calculate(mage, Target() with { DefenceDodge = 999, DistanceDefenceDodge = 999 }, MeleeSkill with { Type = 3 });

            Assert.AreNotEqual(NosCore.Packets.Enumerations.SuPacketHitMode.Miss, result.HitMode);
        }

        [TestMethod]
        [DataRow((byte)1, (byte)2)]
        [DataRow((byte)2, (byte)3)]
        [DataRow((byte)4, (byte)1)]
        public void ASkillOfAnotherElementThanTheCastersAddsNoElementalDamage(byte casterElement, byte skillElement)
        {
            var attacker = Player(CharacterClassType.Swordsman) with { Element = casterElement, ElementRate = 100 };

            Assert.AreEqual(Hit(attacker, Target(), MeleeSkill),
                Hit(attacker, Target(), MeleeSkill with { Element = skillElement }));
        }

        [TestMethod]
        [DataRow((byte)1)]
        [DataRow((byte)2)]
        [DataRow((byte)3)]
        [DataRow((byte)4)]
        public void FullResistanceToTheSkillsElementCancelsTheElementalDamage(byte element)
        {
            var attacker = Player(CharacterClassType.Swordsman) with { Element = element, ElementRate = 100 };
            var skill = MeleeSkill with { Element = element };
            var resistant = Target() with
            {
                FireResistance = element == 1 ? 100 : 0,
                WaterResistance = element == 2 ? 100 : 0,
                LightResistance = element == 3 ? 100 : 0,
                DarkResistance = element == 4 ? 100 : 0,
            };

            Assert.IsTrue(Hit(attacker, Target(), skill) > Hit(attacker, Target(), MeleeSkill));
            Assert.AreEqual(Hit(attacker, Target(), MeleeSkill), Hit(attacker, resistant, skill));
        }

        [TestMethod]
        [DataRow((byte)1)]
        [DataRow((byte)2)]
        [DataRow((byte)3)]
        [DataRow((byte)4)]
        public void LoweringTheEnemysResistanceCountsOnlyForTheSkillsElement(byte element)
        {
            var attacker = Player(CharacterClassType.Swordsman) with { Element = element, ElementRate = 100 };
            var skill = MeleeSkill with { Element = element };
            var lowered = attacker with
            {
                EnemyFireResistance = element == 1 ? -50 : 0,
                EnemyWaterResistance = element == 2 ? -50 : 0,
                EnemyLightResistance = element == 3 ? -50 : 0,
                EnemyDarkResistance = element == 4 ? -50 : 0,
            };
            var otherLowered = attacker with
            {
                EnemyFireResistance = element != 1 ? -50 : 0,
                EnemyWaterResistance = element != 2 ? -50 : 0,
                EnemyLightResistance = element != 3 ? -50 : 0,
                EnemyDarkResistance = element != 4 ? -50 : 0,
            };

            Assert.IsTrue(Hit(lowered, Target(), skill) > Hit(attacker, Target(), skill));
            Assert.AreEqual(Hit(attacker, Target(), skill), Hit(otherLowered, Target(), skill));
        }
    }
}
