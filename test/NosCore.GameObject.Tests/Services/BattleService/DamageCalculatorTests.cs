//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;
using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DamageCalculatorTests
    {
        private static readonly SkillInfo MeleeSkill = new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private static readonly SkillInfo MagicSkill = MeleeSkill with { Type = 2 };

        private static Mock<IRandomProvider> Rng(double[] doubles, int[]? ints = null)
        {
            var dq = new Queue<double>(doubles);
            var iq = ints == null ? new Queue<int>() : new Queue<int>(ints);
            var mock = new Mock<IRandomProvider>();
            mock.Setup(r => r.NextDouble()).Returns(() => dq.Count > 0 ? dq.Dequeue() : 0.5);
            mock.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>()))
                .Returns<int, int>((lo, _) => iq.Count > 0 ? iq.Dequeue() : lo);
            return mock;
        }

        // The dodge formula peaks around multiplier=5 with ~80% dodge chance. With
        // attacker HitRate 0 and defender Dodge 100 → multiplier = 100 / 1 = 100 → clamp 5
        // → chance ≈ 79.6%. Forcing RNG to 0 (roll below chance) produces a miss.
        private static BCardDto ElementLine(BCardEffect effect, int points) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = points };

        [TestMethod]
        public void MissWhenDodgeRollLanding()
        {
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 0.0 }).Object); // 0 * 100 = 0, <= 79 = dodge
            var attacker = StatsBuilder.Default() with { HitRate = 0, Class = CharacterClassType.Swordsman };
            var defender = StatsBuilder.Default() with { DefenceDodge = 100 };

            var result = calc.Calculate(attacker, defender, MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.Miss, result.HitMode);
            Assert.AreEqual(0, result.Damage);
        }

        [TestMethod]
        [DataRow(false, (byte)50, 0.20, false)]
        [DataRow(false, (byte)60, 0.20, true)]
        [DataRow(false, (byte)80, 0.50, true)]
        [DataRow(true, (byte)80, 0.50, false)]
        public void OnlyAMonstersMissChanceGrowsWithTheTargetsLevel(bool attackerIsPlayer, byte targetLevel, double roll, bool misses)
        {
            var attacker = StatsBuilder.Default() with { IsPlayer = attackerIsPlayer, Level = 50, HitRate = 100, MinHit = 100, MaxHit = 100 };
            var target = StatsBuilder.Default() with { Level = targetLevel, DefenceDodge = 100 };

            var result = TestDamageCalculator.With(Rng(doubles: new[] { roll, 1.0 }).Object).Calculate(attacker, target, MeleeSkill);

            Assert.AreEqual(misses, result.HitMode == SuPacketHitMode.Miss);
        }

        [TestMethod]
        [DataRow((byte)50, 100, 0.11, false)]
        [DataRow((byte)50, 0, 0.29, true)]
        [DataRow((byte)50, 0, 0.31, false)]
        [DataRow((byte)60, 100, 0.29, true)]
        [DataRow((byte)60, 100, 0.31, false)]
        [DataRow((byte)99, 0, 0.61, false)]
        public void APlayerMissesAMonsterByDodgeAndLevel(byte monsterLevel, int hitRate, double roll, bool misses)
        {
            var player = StatsBuilder.Default() with { IsPlayer = true, Level = 50, HitRate = hitRate, MinHit = 100, MaxHit = 100 };
            var monster = StatsBuilder.Default() with { IsMonster = true, Level = monsterLevel, DefenceDodge = 100 };

            var result = TestDamageCalculator.With(Rng(doubles: new[] { roll, 1.0 }).Object).Calculate(player, monster, MeleeSkill);

            Assert.AreEqual(misses, result.HitMode == SuPacketHitMode.Miss);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman, false)]
        [DataRow(CharacterClassType.Archer, true)]
        public void OnlyASwordsmanAimsRangedSkillsWithTheSecondWeapon(CharacterClassType cls, bool misses)
        {
            var player = StatsBuilder.Default() with { IsPlayer = true, Class = cls, Level = 50, HitRate = 0, DistanceRate = 200 };
            var monster = StatsBuilder.Default() with { IsMonster = true, Level = 50, DistanceDefenceDodge = 200 };

            var result = TestDamageCalculator.With(Rng(doubles: new[] { 0.40, 1.0 }).Object).Calculate(player, monster, RangedSkill);

            Assert.AreEqual(misses, result.HitMode == SuPacketHitMode.Miss);
        }

        [TestMethod]
        public void MageSkillsIgnoreDodge()
        {
            // Type 2 (magic) skill skips dodge entirely. Even with insane
            // defender dodge the hit lands.
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 0.0, 1.0 }, ints: new[] { 100 }).Object);
            var attacker = StatsBuilder.Default() with { Class = CharacterClassType.Mage, MinHit = 100, MaxHit = 100 };
            var defender = StatsBuilder.Default() with { DefenceDodge = 999 };

            var result = calc.Calculate(attacker, defender, MagicSkill);

            Assert.AreNotEqual(SuPacketHitMode.Miss, result.HitMode);
            Assert.IsTrue(result.Damage > 0);
        }

        [TestMethod]
        public void AMagiciansRangedSkillCanMiss()
        {
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 0.0 }).Object);
            var attacker = StatsBuilder.Default() with { HitRate = 0, Class = CharacterClassType.Mage };
            var defender = StatsBuilder.Default() with { DistanceDefenceDodge = 100 };

            var result = calc.Calculate(attacker, defender, RangedSkill);

            Assert.AreEqual(SuPacketHitMode.Miss, result.HitMode);
            Assert.AreEqual(0, result.Damage);
        }

        [TestMethod]
        public void MagicSkillsHitWithTheMagicAttack()
        {
            var attacker = StatsBuilder.Default() with { Class = CharacterClassType.Mage, MinHit = 100, MaxHit = 100, MinMagic = 500, MaxMagic = 500 };

            var magic = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MagicSkill);
            var melee = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object)
                .Calculate(attacker with { Class = CharacterClassType.Swordsman }, StatsBuilder.Default(), MeleeSkill);

            Assert.IsTrue(magic.Damage > melee.Damage + 300, $"magic {magic.Damage}, melee {melee.Damage}");
        }

        [TestMethod]
        public void AWeaponRollCannotLiftAMagicHitAboveItsMagicBounds()
        {
            var mage = StatsBuilder.Default() with
            {
                IsPlayer = true, Class = CharacterClassType.Mage, MagicDefence = 0,
                MinHit = 200, MaxHit = 300, MinMagic = 100, MaxMagic = 150,
            };
            var defender = StatsBuilder.Default() with { MagicDefence = 0 };

            var weaponRolledHigh = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 200 }).Object)
                .Calculate(mage with { WeaponMinHit = 100, WeaponMaxHit = 200 }, defender, MagicSkill);
            var atMagicMax = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object)
                .Calculate(mage with { MinMagic = 150 }, defender, MagicSkill);

            Assert.AreEqual(atMagicMax.Damage, weaponRolledHigh.Damage);
        }

        [TestMethod]
        [DataRow(true, 100, 0.5, true)]
        [DataRow(true, 40, 0.5, false)]
        [DataRow(true, 0, 0.0, false)]
        [DataRow(false, 100, 0.0, false)]
        public void OnlyAPlayerCallsTheOnyxDragon(bool isPlayer, int chance, double roll, bool expected)
        {
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0, roll }, ints: new[] { 100 }).Object);
            var attacker = StatsBuilder.Default() with
            {
                IsPlayer = isPlayer, HitRate = 100, MinHit = 100, MaxHit = 100, OnyxDragonChance = chance
            };
            var defender = StatsBuilder.Default() with { DefenceDodge = 0 };

            var result = calc.Calculate(attacker, defender, MeleeSkill);

            Assert.AreEqual(expected, result.OnyxDragon);
        }

        [TestMethod]
        public void DamageFlooredWhenDefenceExceedsAttack()
        {
            // Big armor, small hit — damage should floor (it is randomised in 1..5 when
            // total < 5 so we can't assert exact, but it must be positive).
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 50, 3 }).Object);
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 50, MaxHit = 50 };
            var defender = StatsBuilder.Default() with { Defence = 9999, DefenceDodge = 0 };

            var result = calc.Calculate(attacker, defender, MeleeSkill);

            Assert.IsTrue(result.Damage >= 1, "damage should floor to at least 1");
        }

        [TestMethod]
        [DataRow((byte)44, false, 0)]
        [DataRow((byte)60, true, 180)]
        [DataRow((byte)60, false, 0)]
        public void AHighLevelMonsterAddsItsLevelDamageOnlyToAPlayer(byte level, bool defenderIsPlayer, int extra)
        {
            var attacker = StatsBuilder.Default() with { Level = level, Morale = 0, HitRate = 100, MinHit = 100, MaxHit = 100 };
            var defender = StatsBuilder.Default() with { IsPlayer = defenderIsPlayer, Level = 0, DefenceDodge = 0 };

            var result = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, defender, MeleeSkill);
            var withoutLevel = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker with { Level = 1 }, defender, MeleeSkill);

            Assert.AreEqual(withoutLevel.Damage + extra, result.Damage);
        }

        [TestMethod]
        public void CriticalBoostsDamage()
        {
            // Hit roll 1.0 (no dodge), crit roll 0.0 (crit lands, critChance=100).
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.0 }, ints: new[] { 100 }).Object);
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 100, CriticalRate = 200,
            };
            var defender = StatsBuilder.Default();

            var result = calc.Calculate(attacker, defender, MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.CriticalAttack, result.HitMode);
            Assert.IsTrue(result.Damage >= 150, $"expected ≥150, got {result.Damage}");
        }

        // A defender's critical damage decrease shrinks the critical bonus, not the whole hit.
        [TestMethod]
        public void ADefendersCriticalDamageDecreaseShrinksTheCriticalBonus()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 100, CriticalRate = 200,
            };

            var full = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var halved = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default() with { CriticalDamageReceived = -50 }, MeleeSkill);

            var baseDamage = full.Damage / 3;
            Assert.AreEqual(SuPacketHitMode.CriticalAttack, halved.HitMode);
            Assert.AreEqual(baseDamage * 2, halved.Damage);
        }

        [TestMethod]
        [DataRow(20, 0, 120)]
        [DataRow(0, -25, 75)]
        [DataRow(20, -25, 95)]
        public void FinalCriticalPercentagesScaleTheWholeCriticalHit(int dealt, int taken, int expectedPercent)
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 100, CriticalRate = 200,
            };

            var plain = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var scaled = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker with { FinalCriticalDamagePercent = dealt },
                    StatsBuilder.Default() with { FinalCriticalDamageTakenPercent = taken }, MeleeSkill);

            Assert.AreEqual(plain.Damage * expectedPercent / 100, scaled.Damage);
        }

        [TestMethod]
        public void FinalCriticalPercentagesLeaveANormalHitAlone()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100 };

            var plain = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var scaled = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker with { FinalCriticalDamagePercent = 50 }, StatsBuilder.Default(), MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, scaled.HitMode);
            Assert.AreEqual(plain.Damage, scaled.Damage);
        }

        [TestMethod]
        public void ADefenderMoreLikelyToReceiveCriticalsTurnsAMissedCriticalRollIntoACritical()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 10, CriticalRate = 200,
            };

            var plain = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.25 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var exposed = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.25 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default() with { CriticalReceivedChance = 20 }, MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, plain.HitMode);
            Assert.AreEqual(SuPacketHitMode.CriticalAttack, exposed.HitMode);
        }

        [TestMethod]
        public void ADefenderLessLikelyToReceiveCriticalsTurnsACriticalRollIntoAPlainHit()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 30, CriticalRate = 200,
            };

            var guarded = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 0.25 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default() with { CriticalReceivedChance = -10 }, MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, guarded.HitMode);
        }

        [TestMethod]
        public void ASkillsOwnCriticalChanceCountsForItsHit()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 10, CriticalRate = 200,
            };
            var piercing = MeleeSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.Critical, SubType = 11, FirstData = 20 } },
            };

            var plain = Calculator(1.0, 0.25).Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var sharpened = Calculator(1.0, 0.25).Calculate(attacker, StatsBuilder.Default(), piercing);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, plain.HitMode);
            Assert.AreEqual(SuPacketHitMode.CriticalAttack, sharpened.HitMode);
        }

        [TestMethod]
        public void ASkillsOwnCriticalDamageRaisesItsCritical()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 100, CriticalRate = 100,
            };
            var heavy = MeleeSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.Critical, SubType = 21, FirstData = 100 } },
            };

            var plain = Calculator(1.0, 0.0).Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var raised = Calculator(1.0, 0.0).Calculate(attacker, StatsBuilder.Default(), heavy);
            var stronger = Calculator(1.0, 0.0).Calculate(attacker with { CriticalRate = 200 }, StatsBuilder.Default(), MeleeSkill);

            Assert.AreEqual(SuPacketHitMode.CriticalAttack, raised.HitMode);
            Assert.IsTrue(raised.Damage > plain.Damage);
            Assert.AreEqual(stronger.Damage, raised.Damage);
        }

        [TestMethod]
        public void ASkillThatNeverInflictsCriticalsKeepsItsHitPlain()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 100, CriticalRate = 200,
            };
            var blunt = MeleeSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.SpecialCritical, SubType = 21 } },
            };

            var result = Calculator(1.0, 0.0).Calculate(attacker, StatsBuilder.Default(), blunt);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, result.HitMode);
        }

        [TestMethod]
        public void ASkillsCriticalCardsMeantForTheReceiverDoNotChangeItsHit()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                CriticalChance = 10, CriticalRate = 200,
            };
            var exposing = MeleeSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.SpecialCritical, SubType = 31 } },
            };

            var result = Calculator(1.0, 0.25).Calculate(attacker, StatsBuilder.Default(), exposing);

            Assert.AreEqual(SuPacketHitMode.SuccessAttack, result.HitMode);
        }

        private static DamageCalculator Calculator(params double[] rolls) =>
            new(Rng(doubles: rolls, ints: new[] { 100 }).Object, new MonsterLevelDamageService(), new UpgradeBonusService(), new DodgeChanceService(), new MonsterMissChanceService(), new ElementService());

        [TestMethod]
        public void ADefendersChanceToTakeLessDamageCutsTheHitWhenItsRollSucceeds()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100 };
            var guarded = StatsBuilder.Default() with
            {
                ChanceDamageTaken = new[] { new ChanceDamageTaken(30, -50, null) },
            };

            var full = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var halved = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0, 0.1 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, guarded, MeleeSkill);
            var unlucky = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0, 0.5 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, guarded, MeleeSkill);

            Assert.AreEqual(full.Damage / 2, halved.Damage);
            Assert.AreEqual(full.Damage, unlucky.Damage);
        }

        [TestMethod]
        public void AChanceToTakeLessDamageFromMagicLeavesAMeleeHitAlone()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100 };
            var magicGuard = StatsBuilder.Default() with
            {
                ChanceDamageTaken = new[] { new ChanceDamageTaken(100, -50, AttackKind.Magical) },
            };

            var full = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default(), MeleeSkill);
            var melee = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, magicGuard, MeleeSkill);

            Assert.AreEqual(full.Damage, melee.Damage);
        }

        [TestMethod]
        public void ARaceBonusRaisesHitsOnThatRaceOnly()
        {
            var attacker = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100,
                RaceDamage = new[] { new RaceDamage(MonsterRace.HighLevel, (byte)MonsterRaceType.Plant, 50) },
            };
            Func<CombatStats, int> hit = defender =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                    .Calculate(attacker, defender, MeleeSkill).Damage;

            var plant = StatsBuilder.Default() with { Race = MonsterRace.HighLevel, RaceType = (byte)MonsterRaceType.Plant };
            var full = hit(StatsBuilder.Default());

            Assert.AreEqual(full * 3 / 2, hit(plant));
            Assert.AreEqual(full, hit(plant with { RaceType = (byte)MonsterRaceType.Animal }));
            Assert.AreEqual(full, hit(plant with { Race = MonsterRace.LowLevel }));
        }

        // 32 against a plain chicken, as in the class-table test below; the card's attack adds straight on.
        [TestMethod]
        public void ARaceSpecialisationAddsAttackAgainstThatRaceOnly()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26) with
            {
                RaceAttack = new[] { new RaceAttack(MonsterRace.HighLevel, (byte)MonsterRaceType.Plant, 150) },
            };
            var plant = Chicken() with { Race = MonsterRace.HighLevel, RaceType = (byte)MonsterRaceType.Plant };

            Assert.AreEqual(182, Hit(swordsman, plant, MeleeSkill));
            Assert.AreEqual(32, Hit(swordsman, plant with { RaceType = (byte)MonsterRaceType.Animal }, MeleeSkill));
            Assert.AreEqual(32, Hit(swordsman, plant with { Race = MonsterRace.LowLevel }, MeleeSkill));
            Assert.AreEqual(32, Hit(swordsman, Chicken(), MeleeSkill));
        }

        [TestMethod]
        public void ARaceCardOnTheSkillAddsAttackLikeOneOnTheStats()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26);
            var specialised = MeleeSkill with
            {
                BCards = new[]
                {
                    new BCardDto
                    {
                        Type = BCardType.CardType.SpecialisationBuffResistance, SubType = 11, FirstData = 10, SecondData = 150,
                    },
                },
            };
            var plant = Chicken() with { Race = MonsterRace.HighLevel, RaceType = (byte)MonsterRaceType.Plant };

            Assert.AreEqual(182, Hit(swordsman, plant, specialised));
            Assert.AreEqual(32, Hit(swordsman, Chicken(), specialised));
        }

        [TestMethod]
        public void AReducedRaceSpecialisationTakesAttackAwayAgainstThatRace()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26) with
            {
                RaceAttack = new[] { new RaceAttack(MonsterRace.Undead, (byte)MonsterRaceType.Monster, -20) },
            };
            var undead = Chicken() with { Race = MonsterRace.Undead, RaceType = (byte)MonsterRaceType.Monster };

            Assert.AreEqual(12, Hit(swordsman, undead, MeleeSkill));
        }

        [TestMethod]
        [DataRow(44, 0)]
        [DataRow(45, 45)]
        [DataRow(55, 110)]
        [DataRow(70, 350)]
        [DataRow(90, 450)]
        public void AMonsterFromLevel45OnTakesAFlatAmountOffAPlayersHit(int level, int less)
        {
            var archer = Player(CharacterClassType.Archer, level, attack: 1000);
            var target = Chicken() with { Level = level, Morale = level };

            Assert.AreEqual(Hit(archer, target, MeleeSkill) - less, Hit(archer, target with { IsMonster = true }, MeleeSkill));
        }

        [TestMethod]
        public void AWeakHitOnAHighLevelMonsterStillScratchesIt()
        {
            var archer = Player(CharacterClassType.Archer, 90, attack: 100);

            Assert.IsTrue(Hit(archer, Chicken() with { Level = 90, Morale = 90, IsMonster = true }, MeleeSkill) is >= 1 and <= 5);
        }

        [TestMethod]
        public void AnAmbushAddsItsDamageToALandedBlow()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26);

            Assert.AreEqual(332, Hit(swordsman, Chicken(), MeleeSkill with { AmbushDamage = 300 }));
        }

        [TestMethod]
        public void StoredDamageIsAddedToALandedBlow()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26);

            Assert.AreEqual(1032, Hit(swordsman, Chicken(), MeleeSkill with { StoredDamage = 1000 }));
        }

        [TestMethod]
        public void AnAmbushNeverWrapsAHitPastTheLargestDamage()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: int.MaxValue / 2);

            Assert.AreEqual(int.MaxValue, Hit(swordsman, Chicken(), MeleeSkill with { AmbushDamage = int.MaxValue }));
        }

        [TestMethod]
        public void AnAmbushAddsNothingToAMiss()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100 };
            var dodger = StatsBuilder.Default() with { GuaranteedDodgeChance = 100 };

            var result = TestDamageCalculator.With(Rng(doubles: new[] { 0.0, 0.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, dodger, MeleeSkill with { AmbushDamage = 300 });

            Assert.AreEqual(0, result.Damage);
        }

        [TestMethod]
        public void AMapBossBonusRaisesHitsOnMapBossesOnly()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100, MapBossDamagePercent = 20 };
            Func<CombatStats, int> hit = defender =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                    .Calculate(attacker, defender, MeleeSkill).Damage;

            var full = hit(StatsBuilder.Default());

            Assert.AreEqual(full * 6 / 5, hit(StatsBuilder.Default() with { IsMapBoss = true }));
        }

        [TestMethod]
        public void ASealedVesselBonusRaisesHitsOnReleasedMonstersOnly()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100, SealedVesselDamagePercent = 20 };
            Func<CombatStats, int> hit = defender =>
                new DamageCalculator(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object, new MonsterLevelDamageService(), new UpgradeBonusService(), new DodgeChanceService(), new MonsterMissChanceService(), new ElementService())
                    .Calculate(attacker, defender, MeleeSkill).Damage;

            var full = hit(StatsBuilder.Default() with { IsMonster = true });

            Assert.AreEqual(full * 6 / 5, hit(StatsBuilder.Default() with { IsMonster = true, IsSealedVesselMonster = true }));
        }

        [TestMethod]
        public void AHugeHitWithAMapBossBonusDoesNotWrap()
        {
            var attacker = StatsBuilder.Default() with { HitRate = 100, MinHit = 1_000_000_000, MaxHit = 1_000_000_000, MapBossDamagePercent = 200 };
            var damage = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object)
                .Calculate(attacker, StatsBuilder.Default() with { IsMapBoss = true }, MeleeSkill).Damage;

            Assert.IsTrue(damage > 1_000_000_000, $"got {damage}");
        }

        [TestMethod]
        public void MoraleAddsFlatDamage()
        {
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 10 }).Object);
            var without = calc.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 10, MaxHit = 10, Morale = 10 },
                StatsBuilder.Default() with { Level = 0 },
                MeleeSkill);

            var calc2 = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 10 }).Object);
            var with = calc2.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 10, MaxHit = 10, Morale = 50 },
                StatsBuilder.Default() with { Level = 0 },
                MeleeSkill);

            Assert.IsTrue(with.Damage > without.Damage, $"higher morale should deal more damage: {with.Damage} vs {without.Damage}");
        }

        [TestMethod]
        public void ElementBonusAddsDamage()
        {
            var baseCalc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object);
            var elementCalc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 100 }).Object);
            var skill = MeleeSkill with { Element = 1 };

            var baseline = baseCalc.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100, Element = 0, ElementRate = 0 },
                StatsBuilder.Default(),
                skill with { Element = 0 });

            var fire = elementCalc.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100, Element = 1, ElementRate = 100 },
                StatsBuilder.Default() with { Element = 2 /*water: weak to fire*/ },
                skill);

            Assert.IsTrue(fire.Damage > baseline.Damage, $"fire vs water should exceed neutral: {fire.Damage} vs {baseline.Damage}");
        }

        [TestMethod]
        public void DefenceCutsOnlyThePhysicalShareOfAnElementalHit()
        {
            var attacker = StatsBuilder.Default() with
            {
                IsPlayer = true, HitRate = 100, MinHit = 200, MaxHit = 200, WeaponMinHit = 200, WeaponMaxHit = 200,
                Element = 1, ElementRate = 100,
            };
            var skill = MeleeSkill with { Element = 1 };
            DamageResult HitThrough(int defence) =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object)
                    .Calculate(attacker, StatsBuilder.Default() with { Element = 2, Defence = defence }, skill);

            Assert.AreEqual(100, HitThrough(0).Damage - HitThrough(100).Damage);
        }

        [TestMethod]
        [DataRow(0, 0, 0, 0)]
        [DataRow(0, 200, 0, 400)]
        [DataRow(0, 0, 20, 40)]
        [DataRow(50, 200, 20, 640)]
        public void ElementPointsAreAddedToTheElementalShare(int rate, int gearPoints, int skillPoints, int expected)
        {
            var monster = StatsBuilder.Default() with
            {
                HitRate = 100, MinHit = 100, MaxHit = 100, Element = 1, ElementRate = rate, ElementalAttack = gearPoints,
            };
            var skill = MeleeSkill with { Element = 1, BCards = [ElementLine(BCardEffect.ElementFireIncreased, skillPoints), ElementLine(BCardEffect.ElementWaterIncreased, 999)] };
            var water = StatsBuilder.Default() with { Element = 2 };
            DamageResult Hit(CombatStats attacker, SkillInfo with) =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object).Calculate(attacker, water, with);

            // ((100 + 100) x rate + points) x 2 against water.
            Assert.AreEqual(expected, Hit(monster, skill).Damage - Hit(monster, skill with { Element = 0 }).Damage);
        }

        [TestMethod]
        [DataRow(true, false, 1, 400)]
        [DataRow(true, false, 0, 0)]
        [DataRow(true, true, 1, 0)]
        [DataRow(false, false, 1, 0)]
        public void ANeutralSkillCarriesTheFairysElementWithoutItsRate(bool isPlayer, bool isTransformed, int fairyElement, int expected)
        {
            var attacker = StatsBuilder.Default() with
            {
                IsPlayer = isPlayer, IsTransformed = isTransformed, HitRate = 100, MinHit = 100, MaxHit = 100,
                Element = (byte)fairyElement, ElementRate = 85, ElementalAttack = 200,
            };
            var water = StatsBuilder.Default() with { Element = 2 };
            int Hit(CombatStats with) =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object).Calculate(with, water, MeleeSkill).Damage;

            Assert.AreEqual(expected, Hit(attacker) - Hit(attacker with { Element = 0 }));
            Assert.AreEqual(Hit(attacker), Hit(attacker with { ElementRate = 0 }));
        }

        [TestMethod]
        [DataRow(true, 0, 260)]
        [DataRow(false, 0, 0)]
        [DataRow(true, 2, 0)]
        public void AMonstersNeutralSkillCarriesItsElementAndRate(bool isMonster, int skillElement, int expected)
        {
            var attacker = StatsBuilder.Default() with { IsMonster = isMonster, HitRate = 1000, MinHit = 100, MaxHit = 100, Element = 1, ElementRate = 100 };
            int Hit(CombatStats with) =>
                TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object)
                    .Calculate(with, StatsBuilder.Default(), MeleeSkill with { Element = (byte)skillElement }).Damage;

            // (100 + 100) x 100% x 1.3 against a neutral target.
            Assert.AreEqual(expected, Hit(attacker) - Hit(attacker with { Element = 0 }));
        }

        [TestMethod]
        [DataRow(1, 298)]
        [DataRow(5, 302)]
        public void AnArmouredPlayerStillTakesAMonstersElementalShare(int scratch, int expected)
        {
            var monster = StatsBuilder.Default() with { HitRate = 100, MinHit = 100, MaxHit = 100, Level = 30, Morale = 30, Element = 4, ElementRate = 50 };
            var player = StatsBuilder.Default() with { IsPlayer = true, Level = 60, Defence = 1000, Element = 3, DarkResistance = 10 };
            var calc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { scratch }).Object);

            var hit = calc.Calculate(monster, player, MeleeSkill with { Element = 4 });

            // (100 + 30 of morale - 10 of level + 100) x 50% x 90% x 3 against the opposite element; the armour
            // leaves a scratch of the rest.
            Assert.AreEqual(expected, hit.Damage);
        }

        [TestMethod]
        [DataRow((byte)20, 196)]
        [DataRow((byte)50, 176)]
        [DataRow((byte)80, 157)]
        public void AMonstersElementalShareShrinksAsItsTargetsLevelGrows(byte playerLevel, int expected)
        {
            var monster = StatsBuilder.Default() with { HitRate = 1000, MinHit = 200, MaxHit = 200, Level = 20, Morale = 20, Element = 1, ElementRate = 50 };
            var player = StatsBuilder.Default() with { IsPlayer = true, Level = playerLevel, Morale = playerLevel, Defence = 1000 };

            var hit = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }).Object).Calculate(monster, player, MeleeSkill with { Element = 1 });

            Assert.AreEqual(expected, hit.Damage);
        }

        [TestMethod]
        public void AMonstersHitGetsNoFlatBonusFromItsClass()
        {
            var advCalc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 10 }).Object);
            var otherCalc = TestDamageCalculator.With(Rng(doubles: new[] { 1.0, 1.0 }, ints: new[] { 10 }).Object);

            var adv = advCalc.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 10, MaxHit = 10, Class = CharacterClassType.Adventurer },
                StatsBuilder.Default(),
                MeleeSkill);
            var sword = otherCalc.Calculate(
                StatsBuilder.Default() with { HitRate = 100, MinHit = 10, MaxHit = 10, Class = CharacterClassType.Swordsman },
                StatsBuilder.Default(),
                MeleeSkill);

            Assert.AreEqual(sword.Damage, adv.Damage);
        }

        [TestMethod]
        [DataRow((byte)40, 0)]
        [DataRow((byte)82, 410)]
        public void AMonstersLevelAddsToItsBlowOnAnNpcAsOnAPlayer(byte level, int added)
        {
            var monster = StatsBuilder.Default() with { IsMonster = true, Level = level, Morale = level, HitRate = 999, MinHit = 900, MaxHit = 900 };
            var npc = StatsBuilder.Default() with { IsMonster = true, IsNpc = true, Level = 80, Morale = 80 };
            var plain = Hit(monster, npc with { IsNpc = false }, MeleeSkill);

            Assert.AreEqual(plain + added, Hit(monster, npc, MeleeSkill));
            Assert.AreEqual(plain, Hit(monster with { IsNpc = true }, npc, MeleeSkill));
        }

        [TestMethod]
        [DataRow(true, (byte)0, 250, DisplayName = "An NPC without an element")]
        [DataRow(true, (byte)4, 750, DisplayName = "An NPC of the weak element")]
        [DataRow(false, (byte)0, 325, DisplayName = "A monster without an element")]
        public void AnNpcWithoutAnElementTakesAMonstersElementPlainly(bool isNpc, byte element, int elementalShare)
        {
            var monster = StatsBuilder.Default() with { IsMonster = true, HitRate = 999, MinHit = 400, MaxHit = 400, Element = 3 };
            var target = StatsBuilder.Default() with { IsMonster = true, IsNpc = isNpc, Element = element };

            Assert.AreEqual(Hit(monster, target, MeleeSkill) + elementalShare, Hit(monster with { ElementRate = 50 }, target, MeleeSkill));
        }

        // A level 1 chicken: close defence 18, ranged 17, magic 13, no dodge.
        private static CombatStats Chicken() => StatsBuilder.Default() with
        {
            Level = 1, Morale = 1, Defence = 18, DistanceDefence = 17, MagicDefence = 13,
            DefenceDodge = 0, DistanceDefenceDodge = 0,
        };

        private static CombatStats Player(CharacterClassType cls, int level, int attack, int weapon = 0, int upgrade = 0) =>
            StatsBuilder.Default() with
            {
                IsPlayer = true, Class = cls, Level = level, Morale = level, HitRate = 999,
                MinHit = attack + weapon, MaxHit = attack + weapon, WeaponMinHit = weapon, WeaponMaxHit = weapon,
                MeleeUpgrade = upgrade,
            };

        private static int Hit(CombatStats attacker, CombatStats defender, SkillInfo skill, double roll = 0.5) =>
            TestDamageCalculator.With(Rng(doubles: new[] { roll, roll }).Object).Calculate(attacker, defender, skill).Damage;

        // A naked level 10 swordsman's basic attack does 32 to a chicken: 26 + 15 - 18 + (10 - 1).
        [TestMethod]
        public void APlayersAttackIsItsClassTableAndFifteenLessDefencePlusTheLevelGap()
        {
            Assert.AreEqual(32, Hit(Player(CharacterClassType.Swordsman, 10, attack: 26), Chicken(), MeleeSkill));
        }

        [TestMethod]
        public void AnAdventurerGetsNoExtraFlatDamage()
        {
            Assert.AreEqual(25, Hit(Player(CharacterClassType.Adventurer, 10, attack: 19), Chicken(), MeleeSkill));
        }

        // The mage's basic attack carries "magic attack +60" of its own: 26 + 15 + 60 - 13 + 9.
        [TestMethod]
        public void ASkillsOwnAttackBonusAddsToTheMatchingAttack()
        {
            var basicMagic = MagicSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower, SubType = 41, FirstData = 60 } },
            };

            Assert.AreEqual(97, Hit(Player(CharacterClassType.Mage, 10, attack: 26), Chicken(), basicMagic));
            Assert.AreEqual(32, Hit(Player(CharacterClassType.Swordsman, 10, attack: 26), Chicken(),
                MeleeSkill with { BCards = basicMagic.BCards }));
        }

        // A level 90 monster's "melee attack +20 a level" adds 1800 to the hit, and a magic bonus nothing.
        [TestMethod]
        [DataRow(21, 1800)]
        [DataRow(41, 0)]
        public void AMonstersSkillAddsItsAttackBonus(int subType, int added)
        {
            var monster = StatsBuilder.Default() with { Level = 90, Morale = 90, HitRate = 999, MinHit = 700, MaxHit = 700 };
            var skill = MeleeSkill with
            {
                BCards = [new BCardDto { Type = BCardType.CardType.AttackPower, SubType = (byte)subType, FirstData = 20, IsLevelScaled = true }],
            };

            Assert.AreEqual(Hit(monster, Chicken(), MeleeSkill) + added, Hit(monster, Chicken(), skill));
        }

        // Charge Power's "melee attack +250" on a naked level 10 swordsman's basic attack: 26 + 15 + 250 - 18 + 9.
        [TestMethod]
        public void AChargeAddsItsAttackBonusToTheMatchingAttack()
        {
            var charge = new[] { new BCardDto { Type = BCardType.CardType.AttackPower, SubType = 21, FirstData = 250 } };

            Assert.AreEqual(282, Hit(Player(CharacterClassType.Swordsman, 10, attack: 26), Chicken(), MeleeSkill with { ChargeBCards = charge }));
            Assert.AreEqual(97, Hit(Player(CharacterClassType.Mage, 10, attack: 26), Chicken(), MagicSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower, SubType = 41, FirstData = 60 } },
                ChargeBCards = charge,
            }));
        }

        // Level 30 swordsman, 100 weapon attack at +5: the upgrade adds 43% of the weapon only.
        [TestMethod]
        public void AWeaponUpgradeScalesOnlyTheWeaponsAttack()
        {
            Assert.AreEqual(188, Hit(Player(CharacterClassType.Swordsman, 30, attack: 62, weapon: 100), Chicken(), MeleeSkill));
            Assert.AreEqual(231, Hit(Player(CharacterClassType.Swordsman, 30, attack: 62, weapon: 100, upgrade: 5), Chicken(), MeleeSkill));
        }

        // An attack decrease of 86 on 62 + 100 leaves the rest at -24, which still counts: 76 + 15 - 18 + 29.
        [TestMethod]
        public void AnAttackDecreaseLargerThanTheClassAttackStillCounts()
        {
            Assert.AreEqual(102, Hit(Player(CharacterClassType.Swordsman, 30, attack: -24, weapon: 100), Chicken(), MeleeSkill));
        }

        // A dagger skill swings the archer's secondary weapon, but melee bonuses still apply: 26 + 15 + 20 - 18 + 9.
        [TestMethod]
        public void AnArchersDaggerSkillTakesTheMeleeAttackBonus()
        {
            var archer = StatsBuilder.Default() with
            {
                IsPlayer = true, Class = CharacterClassType.Archer, Level = 10, Morale = 10, HitRate = 999,
                DistanceRate = 999, MinDistance = 26, MaxDistance = 26,
            };
            var daggerWithBonus = MeleeSkill with
            {
                UsesSecondaryWeapon = true,
                BCards = new[] { new BCardDto { Type = BCardType.CardType.AttackPower, SubType = 21, FirstData = 20 } },
            };

            Assert.AreEqual(52, Hit(archer, Chicken(), daggerWithBonus));
        }

        [TestMethod]
        public void AMeleeSkillFiredWithTheSecondaryWeaponUsesItsDamage()
        {
            var swordsman = Player(CharacterClassType.Swordsman, 10, attack: 26) with
            {
                DistanceRate = 999, MinDistance = 500, MaxDistance = 500,
            };

            Assert.IsTrue(Hit(swordsman, Chicken(), MeleeSkill with { UsesSecondaryWeapon = true })
                > Hit(swordsman, Chicken(), MeleeSkill));
        }

        [TestMethod]
        public void AnArchersMeleeSkillWithoutTheFlagUsesTheMainWeapon()
        {
            var archer = StatsBuilder.Default() with
            {
                IsPlayer = true, Class = CharacterClassType.Archer, Level = 10, Morale = 10, HitRate = 999,
                MinHit = 26, MaxHit = 26, DistanceRate = 999, MinDistance = 500, MaxDistance = 500,
            };

            Assert.IsTrue(Hit(archer, Chicken(), MeleeSkill) < 100);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman, false, AttackKind.Melee)]
        [DataRow(CharacterClassType.Swordsman, true, AttackKind.Ranged)]
        [DataRow(CharacterClassType.Archer, false, AttackKind.Ranged)]
        [DataRow(CharacterClassType.Archer, true, AttackKind.Melee)]
        [DataRow(CharacterClassType.Mage, false, AttackKind.Magical)]
        [DataRow(CharacterClassType.Mage, true, AttackKind.Ranged)]
        [DataRow(CharacterClassType.MartialArtist, false, AttackKind.Melee)]
        [DataRow(CharacterClassType.MartialArtist, true, AttackKind.Ranged)]
        public void ASkillThatFollowsTheClassUsesTheWeaponItIsFiredWith(CharacterClassType attackerClass, bool secondary,
            AttackKind kind)
        {
            var attacker = StatsBuilder.Default() with
            {
                IsPlayer = true, Class = attackerClass, HitRate = 999, DistanceRate = 999,
                MinHit = 100, MaxHit = 100, MinDistance = 500, MaxDistance = 500,
            };
            var skill = MeleeSkill with { Type = 5, UsesSecondaryWeapon = secondary };

            Assert.AreEqual(kind, DamageCalculator.KindOf(skill, attackerClass));
            Assert.AreEqual(secondary, Hit(attacker, Chicken(), skill) > 400);
        }

        // The attack is 77 with the flat 15, so half more adds 38 whatever the target's defence.
        [TestMethod]
        [DataRow(18)]
        [DataRow(60)]
        public void AnAttackPowerSurgeRaisesTheAttackBeforeTheDefence(int defence)
        {
            var swordsman = Player(CharacterClassType.Swordsman, 30, attack: 62);
            var target = Chicken() with { Defence = defence };

            Assert.AreEqual(Hit(swordsman, target, MeleeSkill) + 38,
                Hit(swordsman with { AttackPowerChance = [new ChanceDamage(100, 50)] }, target, MeleeSkill));
        }

        // A 70% critical adds 70% of attack less defence, 159, and not of the 29 level gap.
        [TestMethod]
        public void ACriticalHitLeavesTheLevelGapOutOfItsBonus()
        {
            var attacker = Player(CharacterClassType.Swordsman, 30, attack: 62, weapon: 100) with
            {
                CriticalChance = 100, CriticalRate = 70,
            };

            Assert.AreEqual(299, Hit(attacker, Chicken(), MeleeSkill, roll: 0.5));
        }

        // The lowest roll of a 100 to 1100 weapon is 600 on a critical: (600 + 62 + 15 - 18) x 1.7 + 29.
        [TestMethod]
        public void ACriticalHitRollsTheUpperHalfOfTheWeapon()
        {
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.NextDouble()).Returns(0.5);
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int min, int _) => min);
            var attacker = Player(CharacterClassType.Swordsman, 30, attack: 62) with
            {
                MinHit = 162, MaxHit = 1162, WeaponMinHit = 100, WeaponMaxHit = 1100, CriticalRate = 70,
            };

            int LowestHit(int criticalChance) => TestDamageCalculator.With(random.Object)
                .Calculate(attacker with { CriticalChance = criticalChance }, Chicken(), MeleeSkill).Damage;

            Assert.AreEqual(188, LowestHit(criticalChance: 0));
            Assert.AreEqual(1149, LowestHit(criticalChance: 100));
        }

        private static readonly SkillInfo RangedSkill = MeleeSkill with { Type = 1 };

        private static CombatStats Archer() => Player(CharacterClassType.Archer, 30, attack: 0) with
        {
            MinDistance = 300, MaxDistance = 300, DistanceRate = 999,
        };

        [TestMethod]
        public void ARangedHitOnANeighbouringCellKeepsSeventyPercentOfWhatPassesTheDefence()
        {
            var far = Hit(Archer() with { TargetDistance = 2 }, Chicken(), RangedSkill);
            var near = Hit(Archer() with { TargetDistance = 1 }, Chicken(), RangedSkill);
            var gap = 30 - 1;

            Assert.AreEqual((int)Math.Ceiling((far - gap) * 0.7) + gap, near);
        }

        [TestMethod]
        public void ARangedHitOnTheSameCellKeepsSeventyPercentOfWhatPassesTheDefence()
        {
            Assert.AreEqual(Hit(Archer() with { TargetDistance = 1 }, Chicken(), RangedSkill),
                Hit(Archer() with { TargetDistance = 0 }, Chicken(), RangedSkill));
        }

        [TestMethod]
        public void ARangedHitTwoCellsAwayKeepsItsDamage()
        {
            Assert.AreEqual(Hit(Archer(), Chicken(), RangedSkill), Hit(Archer() with { TargetDistance = 2 }, Chicken(), RangedSkill));
        }

        [TestMethod]
        public void AClassSkillFiredWithTheBowAtCloseRangeLosesDamage()
        {
            var classSkill = MeleeSkill with { Type = 5 };

            Assert.AreEqual(Hit(Archer() with { TargetDistance = 1 }, Chicken(), RangedSkill),
                Hit(Archer() with { TargetDistance = 1 }, Chicken(), classSkill));
        }

        [TestMethod]
        [DataRow(CharacterClassType.Swordsman)]
        [DataRow(CharacterClassType.Mage)]
        public void AClassSkillFiredWithTheSecondaryWeaponAtCloseRangeLosesDamage(CharacterClassType attackerClass)
        {
            var shooter = Player(attackerClass, 30, attack: 0) with { MinDistance = 300, MaxDistance = 300, DistanceRate = 999 };
            var classSkill = MeleeSkill with { Type = 5, UsesSecondaryWeapon = true };
            var far = Hit(shooter with { TargetDistance = 2 }, Chicken(), classSkill);
            var gap = 30 - 1;

            Assert.AreEqual((int)Math.Ceiling((far - gap) * 0.7) + gap, Hit(shooter with { TargetDistance = 1 }, Chicken(), classSkill));
        }

        [TestMethod]
        public void AMeleeHitAtCloseRangeKeepsItsDamage()
        {
            var attacker = Player(CharacterClassType.Swordsman, 10, attack: 26);

            Assert.AreEqual(Hit(attacker, Chicken(), MeleeSkill), Hit(attacker with { TargetDistance = 1 }, Chicken(), MeleeSkill));
        }

        [TestMethod]
        public void ASkillOrCardWithoutTheCloseRangePenaltyKeepsTheFullDamage()
        {
            var far = Hit(Archer(), Chicken(), RangedSkill);
            var noPenaltySkill = RangedSkill with
            {
                BCards = new[] { new BCardDto { Type = BCardEffect.GuarantedDodgeRangedAttackNoPenalty.Type(), SubType = BCardEffect.GuarantedDodgeRangedAttackNoPenalty.SubType() } },
            };

            Assert.AreEqual(far, Hit(Archer() with { TargetDistance = 1 }, Chicken(), noPenaltySkill));
            Assert.AreEqual(far, Hit(Archer() with { TargetDistance = 1, NoCloseRangePenalty = true }, Chicken(), RangedSkill));
        }

        [TestMethod]
        public void AMonstersRangedHitOnANeighbouringCellLosesDamage()
        {
            var monster = StatsBuilder.Default() with { MinHit = 200, MaxHit = 200, MinDistance = 200, MaxDistance = 200, HitRate = 999, DistanceRate = 999 };

            Assert.IsTrue(Hit(monster with { TargetDistance = 1 }, Chicken(), RangedSkill) < Hit(monster, Chicken(), RangedSkill));
        }

        [TestMethod]
        [DataRow(0, 0, 215)]
        [DataRow(120, 0, 335)]
        [DataRow(120, 10, 535)]
        public void AnAttackPercentCoversTheUpgradedWeaponAndTheSkillsOwnAttack(int skillAttack, int upgrade, int wholeAttack)
        {
            var skill = MeleeSkill with { BCards = [ElementLine(BCardEffect.AttackPowerAllAttacksIncreased, skillAttack)] };
            var attacker = Player(CharacterClassType.Swordsman, 10, attack: 200) with { WeaponMinHit = 100, WeaponMaxHit = 100, MeleeUpgrade = upgrade };

            Assert.AreEqual(Hit(attacker, Chicken(), skill) + wholeAttack * 40 / 100,
                Hit(attacker with { AttackPercent = new AttackByKind(40, 0, 0) }, Chicken(), skill));
        }

        [TestMethod]
        public void AnAttackPercentRaisesAMonstersAttackOfItsKind()
        {
            var monster = StatsBuilder.Default() with { IsMonster = true, MinHit = 200, MaxHit = 200, HitRate = 999 };

            Assert.AreEqual(Hit(monster, Chicken(), MeleeSkill) + 80,
                Hit(monster with { AttackPercent = new AttackByKind(40, 90, 90) }, Chicken(), MeleeSkill));
        }

        [TestMethod]
        public void TheDefendersMoraleBonusLowersTheDamage()
        {
            var attacker = Player(CharacterClassType.Swordsman, 10, attack: 26);

            Assert.AreEqual(Hit(attacker, Chicken(), MeleeSkill) - 5, Hit(attacker, Chicken() with { Morale = 6 }, MeleeSkill));
        }

        [TestMethod]
        public void IgnoringTheEnemysMoraleWeighsItsLevelOnly()
        {
            var attacker = Player(CharacterClassType.Swordsman, 10, attack: 26);

            Assert.AreEqual(Hit(attacker, Chicken(), MeleeSkill),
                Hit(attacker with { IgnoresEnemyMorale = true }, Chicken() with { Morale = 6 }, MeleeSkill));
        }

        private static class StatsBuilder
        {
            // Sane defaults that produce a hit at parity under the cubic dodge curve
            // (multiplier ≈ 1 → 23% dodge). Per test overrides with `with { ... }`.
            public static CombatStats Default() => new(
                Level: 10, Class: CharacterClassType.Adventurer, Morale: 10,
                MinHit: 10, MaxHit: 10, HitRate: 50, CriticalChance: 0, CriticalRate: 0, MeleeUpgrade: 0,
                MinDistance: 10, MaxDistance: 10, DistanceRate: 50, DistanceCriticalChance: 0, DistanceCriticalRate: 0, RangedUpgrade: 0,
                Element: 0, ElementRate: 0, ElementRateSp: 0,
                Defence: 10, DistanceDefence: 10, MagicDefence: 10,
                DefenceDodge: 50, DistanceDefenceDodge: 50, DefenceUpgrade: 0,
                FireResistance: 0, WaterResistance: 0, LightResistance: 0, DarkResistance: 0);
        }
    }
}
