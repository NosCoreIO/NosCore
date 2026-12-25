//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Every flat, percentage and factor card a buff can carry, one at a time, on a fire monster
    // whose stats are round numbers. A card wired to the wrong field or with the wrong sign
    // moves a number nothing else looks at, so each pair is pinned here.
    [TestClass]
    public class CardEffectFoldTests
    {
        private const int Attack = 100;
        private const int Defence = 100;
        private const int Concentrate = 50;
        private const int Dodge = 50;
        private const int ElementRate = 20;

        private static CombatStats StatsWith(params BCardDto[] bCards) => StatsOf(1, bCards);

        private static CombatStats StatsOf(byte element, params BCardDto[] bCards)
        {
            var monster = new NpcMonsterDto
            {
                DamageMinimum = Attack,
                DamageMaximum = Attack * 2,
                Concentrate = Concentrate,
                CriticalChance = 10,
                CriticalRate = 50,
                CloseDefence = Defence,
                DistanceDefence = Defence,
                MagicDefence = Defence,
                DefenceDodge = Dodge,
                DistanceDefenceDodge = Dodge,
                Element = element,
                ElementRate = ElementRate,
            };

            return MonsterUnderBuff.Stats(monster, bCards);
        }

        private static BCardDto Card(BCardEffect effect, int value = 10) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = value };

        private static object? Read(CombatStats stats, string property) =>
            typeof(CombatStats).GetProperty(property)?.GetValue(stats);

        [TestMethod]
        [DataRow(BCardEffect.AttackPowerAllAttacksIncreased, nameof(CombatStats.MinHit), 110)]
        [DataRow(BCardEffect.AttackPowerAllAttacksIncreased, nameof(CombatStats.MinDistance), 110)]
        [DataRow(BCardEffect.AttackPowerAllAttacksIncreased, nameof(CombatStats.MinMagic), 110)]
        [DataRow(BCardEffect.AttackPowerAllAttacksDecreased, nameof(CombatStats.MinHit), 90)]
        [DataRow(BCardEffect.AttackPowerAllAttacksDecreased, nameof(CombatStats.MaxDistance), 190)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksIncreased, nameof(CombatStats.MinHit), 110)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksIncreased, nameof(CombatStats.MinDistance), 100)]
        [DataRow(BCardEffect.AttackPowerMeleeAttacksDecreased, nameof(CombatStats.MaxHit), 190)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksIncreased, nameof(CombatStats.MinDistance), 110)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksIncreased, nameof(CombatStats.MinHit), 100)]
        [DataRow(BCardEffect.AttackPowerRangedAttacksDecreased, nameof(CombatStats.MinDistance), 90)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksIncreased, nameof(CombatStats.MinMagic), 110)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksIncreased, nameof(CombatStats.MinHit), 100)]
        [DataRow(BCardEffect.AttackPowerMagicalAttacksDecreased, nameof(CombatStats.MaxMagic), 190)]
        public void FlatAttackCardsMoveTheirOwnRange(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.IncreaseAllAttack, 10, 10, 10)]
        [DataRow(BCardEffect.DecreaseAllAttack, -10, -10, -10)]
        [DataRow(BCardEffect.IncreaseMeleeAttack, 10, 0, 0)]
        [DataRow(BCardEffect.DecreaseMeleeAttack, -10, 0, 0)]
        [DataRow(BCardEffect.IncreaseRangedAttack, 0, 10, 0)]
        [DataRow(BCardEffect.DecreaseRangedAttack, 0, -10, 0)]
        [DataRow(BCardEffect.IncreaseMagicAttack, 0, 0, 10)]
        [DataRow(BCardEffect.DecreaseMagicAttack, 0, 0, -10)]
        public void PercentageAttackCardsAddToTheirOwnKind(BCardEffect effect, int melee, int ranged, int magical)
        {
            Assert.AreEqual(new AttackByKind(melee, ranged, magical), StatsWith(Card(effect)).AttackPercent);
        }

        [TestMethod]
        public void AnAllAttacksPercentOfTheWholeHitLeavesTheAttackAlone()
        {
            var stats = StatsWith(Card(BCardEffect.ItemAttackIncreased));

            Assert.AreEqual(100, stats.MinHit);
            Assert.AreEqual(default, stats.AttackPercent);
            Assert.AreEqual(10, stats.DamageDealtPercent);
        }

        [TestMethod]
        [DataRow(BCardEffect.MultAttackAllAttackIncreased, nameof(CombatStats.MinHit), 200)]
        [DataRow(BCardEffect.MultAttackAllAttackDecreased, nameof(CombatStats.MinMagic), 50)]
        [DataRow(BCardEffect.MultAttackMeleeAttackIncreased, nameof(CombatStats.MinHit), 200)]
        [DataRow(BCardEffect.MultAttackMeleeAttackDecreased, nameof(CombatStats.MinHit), 50)]
        [DataRow(BCardEffect.MultAttackMeleeAttackDecreased, nameof(CombatStats.MinDistance), 100)]
        [DataRow(BCardEffect.MultAttackRangedAttackIncreased, nameof(CombatStats.MinDistance), 200)]
        [DataRow(BCardEffect.MultAttackRangedAttackDecreased, nameof(CombatStats.MinDistance), 50)]
        [DataRow(BCardEffect.MultAttackMagicalAttackIncreased, nameof(CombatStats.MinMagic), 200)]
        [DataRow(BCardEffect.MultAttackMagicalAttackDecreased, nameof(CombatStats.MinMagic), 50)]
        [DataRow(BCardEffect.MultDefenceAllDefenceIncreased, nameof(CombatStats.MagicDefence), 200)]
        [DataRow(BCardEffect.MultDefenceAllDefenceDecreased, nameof(CombatStats.Defence), 50)]
        [DataRow(BCardEffect.MultDefenceMeleeDefenceIncreased, nameof(CombatStats.Defence), 200)]
        [DataRow(BCardEffect.MultDefenceMeleeDefenceDecreased, nameof(CombatStats.Defence), 50)]
        [DataRow(BCardEffect.MultDefenceMeleeDefenceDecreased, nameof(CombatStats.DistanceDefence), 100)]
        [DataRow(BCardEffect.MultDefenceRangedDefenceIncreased, nameof(CombatStats.DistanceDefence), 200)]
        [DataRow(BCardEffect.MultDefenceRangedDefenceDecreased, nameof(CombatStats.DistanceDefence), 50)]
        [DataRow(BCardEffect.MultDefenceMagicalDefenceIncreased, nameof(CombatStats.MagicDefence), 200)]
        [DataRow(BCardEffect.MultDefenceMagicalDefenceDecreased, nameof(CombatStats.MagicDefence), 50)]
        public void FactorCardsMultiplyOrDivide(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect, 2)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.DefenceAllIncreased, nameof(CombatStats.Defence), 110)]
        [DataRow(BCardEffect.DefenceAllIncreased, nameof(CombatStats.MagicDefence), 110)]
        [DataRow(BCardEffect.DefenceAllDecreased, nameof(CombatStats.DistanceDefence), 90)]
        [DataRow(BCardEffect.DefenceMeleeIncreased, nameof(CombatStats.Defence), 110)]
        [DataRow(BCardEffect.DefenceMeleeDecreased, nameof(CombatStats.Defence), 90)]
        [DataRow(BCardEffect.DefenceMeleeDecreased, nameof(CombatStats.MagicDefence), 100)]
        [DataRow(BCardEffect.DefenceRangedIncreased, nameof(CombatStats.DistanceDefence), 110)]
        [DataRow(BCardEffect.DefenceRangedDecreased, nameof(CombatStats.DistanceDefence), 90)]
        [DataRow(BCardEffect.DefenceMagicalIncreased, nameof(CombatStats.MagicDefence), 110)]
        [DataRow(BCardEffect.DefenceMagicalDecreased, nameof(CombatStats.MagicDefence), 90)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDefenceIncreased, nameof(CombatStats.Defence), 110)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDefenceReduced, nameof(CombatStats.MagicDefence), 90)]
        [DataRow(BCardEffect.ItemDefenceIncreased, nameof(CombatStats.DistanceDefence), 110)]
        [DataRow(BCardEffect.CalculatingLevelMeleeDefenceIncreased, nameof(CombatStats.Defence), 110)]
        [DataRow(BCardEffect.CalculatingLevelMeleeDefenceReduced, nameof(CombatStats.Defence), 90)]
        [DataRow(BCardEffect.CalculatingLevelMeleeDefenceReduced, nameof(CombatStats.DistanceDefence), 100)]
        [DataRow(BCardEffect.CalculatingLevelRangedDefenceIncreased, nameof(CombatStats.DistanceDefence), 110)]
        [DataRow(BCardEffect.CalculatingLevelRangedDefenceReduced, nameof(CombatStats.DistanceDefence), 90)]
        [DataRow(BCardEffect.CalculatingLevelMagicDefenceIncreased, nameof(CombatStats.MagicDefence), 110)]
        [DataRow(BCardEffect.CalculatingLevelMagicDefenceReduced, nameof(CombatStats.MagicDefence), 90)]
        public void DefenceCardsMoveTheirOwnDefence(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.TargetAllHitRateIncreased, nameof(CombatStats.HitRate), 60)]
        [DataRow(BCardEffect.TargetAllHitRateIncreased, nameof(CombatStats.DistanceRate), 60)]
        [DataRow(BCardEffect.TargetAllHitRateDecreased, nameof(CombatStats.HitRate), 40)]
        [DataRow(BCardEffect.TargetMeleeHitRateIncreased, nameof(CombatStats.HitRate), 60)]
        [DataRow(BCardEffect.TargetMeleeHitRateDecreased, nameof(CombatStats.HitRate), 40)]
        [DataRow(BCardEffect.TargetMeleeHitRateDecreased, nameof(CombatStats.DistanceRate), 50)]
        [DataRow(BCardEffect.TargetRangedHitRateIncreased, nameof(CombatStats.DistanceRate), 60)]
        [DataRow(BCardEffect.TargetRangedHitRateDecreased, nameof(CombatStats.DistanceRate), 40)]
        [DataRow(BCardEffect.IncreaseHitRate, nameof(CombatStats.HitRate), 55)]
        [DataRow(BCardEffect.HitRateIncreasedPercent, nameof(CombatStats.DistanceRate), 55)]
        [DataRow(BCardEffect.DecreaseHitRate, nameof(CombatStats.HitRate), 45)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgeIncreased, nameof(CombatStats.DefenceDodge), 60)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgeDecreased, nameof(CombatStats.DistanceDefenceDodge), 40)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgingMeleeIncreased, nameof(CombatStats.DefenceDodge), 60)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgingMeleeDecreased, nameof(CombatStats.DefenceDodge), 40)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgingMeleeDecreased, nameof(CombatStats.DistanceDefenceDodge), 50)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgingRangedIncreased, nameof(CombatStats.DistanceDefenceDodge), 60)]
        [DataRow(BCardEffect.DodgeAndDefencePercentDodgingRangedDecreased, nameof(CombatStats.DistanceDefenceDodge), 40)]
        [DataRow(BCardEffect.IncreaseDodge, nameof(CombatStats.DefenceDodge), 55)]
        [DataRow(BCardEffect.DodgeIncreasedPercent, nameof(CombatStats.DistanceDefenceDodge), 55)]
        [DataRow(BCardEffect.DecreaseDodge, nameof(CombatStats.DefenceDodge), 45)]
        public void HitRateAndDodgeCards(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.CriticalInflictingIncreased, nameof(CombatStats.CriticalChance), 20)]
        [DataRow(BCardEffect.CriticalInflictingIncreased, nameof(CombatStats.DistanceCriticalChance), 20)]
        [DataRow(BCardEffect.CriticalInflictingReduced, nameof(CombatStats.CriticalChance), 0)]
        [DataRow(BCardEffect.CriticalDamageIncreased, nameof(CombatStats.CriticalRate), 60)]
        [DataRow(BCardEffect.CriticalDamageIncreasedInflictingReduced, nameof(CombatStats.DistanceCriticalRate), 40)]
        [DataRow(BCardEffect.CriticalReceivingIncreased, nameof(CombatStats.CriticalReceivedChance), 10)]
        [DataRow(BCardEffect.CriticalReceivingDecreased, nameof(CombatStats.CriticalReceivedChance), -10)]
        [DataRow(BCardEffect.CriticalDamageFromCriticalIncreased, nameof(CombatStats.CriticalDamageReceived), 10)]
        [DataRow(BCardEffect.CriticalDamageFromCriticalDecreased, nameof(CombatStats.CriticalDamageReceived), -10)]
        [DataRow(BCardEffect.CountFinalCriticalDamageIncreased, nameof(CombatStats.FinalCriticalDamagePercent), 10)]
        [DataRow(BCardEffect.CountCriticalDamageReduced, nameof(CombatStats.FinalCriticalDamagePercent), -10)]
        [DataRow(BCardEffect.CountCriticalDamageTakenIncreased, nameof(CombatStats.FinalCriticalDamageTakenPercent), 10)]
        [DataRow(BCardEffect.DamageConvertingSkillAdditionalDamageCombo, nameof(CombatStats.ComboDamageTakenPercent), 10)]
        [DataRow(BCardEffect.CountCriticalDamageTakenReduced, nameof(CombatStats.FinalCriticalDamageTakenPercent), -10)]
        public void CriticalCards(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.DamageDamageIncreased, 10)]
        [DataRow(BCardEffect.DamageDamageDecreased, -10)]
        public void DamageTakenCardsLeaveTheBearersOwnAttackAlone(BCardEffect effect, int expected)
        {
            var stats = StatsWith(Card(effect));

            Assert.AreEqual(new AttackByKind(expected, expected, expected), stats.PhysicalDamageTakenPercent);
            Assert.AreEqual(100, stats.MinHit);
            Assert.AreEqual(100, stats.MinMagic);
        }

        [TestMethod]
        [DataRow(BCardEffect.DamageMeleeIncreased, AttackKind.Melee, 10)]
        [DataRow(BCardEffect.DamageMeleeDecreased, AttackKind.Melee, -10)]
        [DataRow(BCardEffect.DamageRangedIncreased, AttackKind.Ranged, 10)]
        [DataRow(BCardEffect.DamageRangedDecreased, AttackKind.Ranged, -10)]
        [DataRow(BCardEffect.DamageMagicalIncreased, AttackKind.Magical, 10)]
        [DataRow(BCardEffect.DamageMagicalDecreased, AttackKind.Magical, -10)]
        public void DamageTakenCardsOfOneKindAlwaysApplyToThatKind(BCardEffect effect, AttackKind kind, int percent)
        {
            var taken = StatsWith(Card(effect)).PhysicalDamageTakenPercent;

            foreach (var other in Enum.GetValues<AttackKind>())
            {
                Assert.AreEqual(other == kind ? percent : 0, taken.Of(other), $"{other}");
            }
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialCriticalAlwaysInflict, nameof(CombatStats.CriticalChanceOverride), 100)]
        [DataRow(BCardEffect.SpecialCriticalNeverInflict, nameof(CombatStats.CriticalChanceOverride), 0)]
        [DataRow(BCardEffect.SpecialCriticalInflictingChancePercent, nameof(CombatStats.CriticalChanceOverride), 10)]
        [DataRow(BCardEffect.SpecialCriticalAlwaysReceives, nameof(CombatStats.CriticalReceivedChanceOverride), 100)]
        [DataRow(BCardEffect.SpecialCriticalNeverReceives, nameof(CombatStats.CriticalReceivedChanceOverride), 0)]
        [DataRow(BCardEffect.SpecialCriticalReceivingChancePercent, nameof(CombatStats.CriticalReceivedChanceOverride), 10)]
        public void CriticalOverrides(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        public void ANeverCriticalOutlastsAnAlwaysOnTheSameEntity()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialCriticalNeverInflict), Card(BCardEffect.SpecialCriticalAlwaysInflict));

            Assert.AreEqual(0, stats.CriticalChanceOverride);
        }

        [TestMethod]
        [DataRow(BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp, nameof(CombatStats.PvpAttackPercent), 10)]
        [DataRow(BCardEffect.LeonaPassiveSkillAttackDecreasedInPvp, nameof(CombatStats.PvpAttackPercent), -10)]
        [DataRow(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp, nameof(CombatStats.PvpDefencePercent), 10)]
        [DataRow(BCardEffect.LeonaPassiveSkillDefenceDecreasedInPvp, nameof(CombatStats.PvpDefencePercent), -10)]
        [DataRow(BCardEffect.PvpDodgeIncreased, nameof(CombatStats.PvpDodgePercent), 10)]
        [DataRow(BCardEffect.PvpDodgeReduced, nameof(CombatStats.PvpDodgePercent), -10)]
        [DataRow(BCardEffect.IncreaseDamageVsAngelPlayers, nameof(CombatStats.AngelDamagePercent), 10)]
        [DataRow(BCardEffect.IncreaseDamageVsDemonPlayers, nameof(CombatStats.DemonDamagePercent), 10)]
        [DataRow(BCardEffect.TargetDamageToMonstersIncreased, nameof(CombatStats.MonsterDamagePercent), 10)]
        [DataRow(BCardEffect.IncreaseDamageToMonsters, nameof(CombatStats.MonsterDamagePercent), 10)]
        [DataRow(BCardEffect.DecreaseDamageToMonsters, nameof(CombatStats.MonsterDamagePercent), -10)]
        [DataRow(BCardEffect.IncreaseDamageVsHidden, nameof(CombatStats.HiddenTargetDamage), 10)]
        [DataRow(BCardEffect.IncreaseDamageFromHidden, nameof(CombatStats.HiddenAttackerDamageTakenPercent), 10)]
        [DataRow(BCardEffect.DecreaseDamageFromHidden, nameof(CombatStats.HiddenAttackerDamageTakenPercent), -10)]
        [DataRow(BCardEffect.LightAndShadowAdditionalDamageWhenHidden, nameof(CombatStats.AmbushDamage), 10)]
        [DataRow(BCardEffect.HideBarrelSkillDamageByDistanceIncreased, nameof(CombatStats.DamagePerCellPercent), 10)]
        [DataRow(BCardEffect.RecoveryAndDamagePercentDecreaseSelfHp, nameof(CombatStats.MaxHpPercentPerHit), 10)]
        [DataRow(BCardEffect.StealBuffChanceSummonOnyxDragon, nameof(CombatStats.OnyxDragonChance), 10)]
        [DataRow(BCardEffect.AbsorbedSpiritResistForcedMovement, nameof(CombatStats.ForcedMovementResistance), 10)]
        [DataRow(BCardEffect.GuarantedDodgeRangedAttackAttackHitChance, nameof(CombatStats.GuaranteedHitChance), 10)]
        [DataRow(BCardEffect.GuarantedDodgeRangedAttackAttackHitChanceNegated, nameof(CombatStats.GuaranteedHitChance), 10)]
        [DataRow(BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropability, nameof(CombatStats.GuaranteedDodgeChance), 10)]
        [DataRow(BCardEffect.GuarantedDodgeRangedAttackAlwaysDodgePropabilityNegated, nameof(CombatStats.GuaranteedDodgeChance), 10)]
        [DataRow(BCardEffect.AttackPowerAttackLevelIncreased, nameof(CombatStats.MeleeUpgrade), 10)]
        [DataRow(BCardEffect.AttackPowerAttackLevelDecreased, nameof(CombatStats.RangedUpgrade), -10)]
        [DataRow(BCardEffect.DefenceDefenceLevelIncreased, nameof(CombatStats.DefenceUpgrade), 10)]
        [DataRow(BCardEffect.DefenceDefenceLevelDecreased, nameof(CombatStats.DefenceUpgrade), -10)]
        [DataRow(BCardEffect.MoraleMoraleIncreased, nameof(CombatStats.Morale), 11)]
        [DataRow(BCardEffect.MoraleMoraleDecreased, nameof(CombatStats.Morale), -9)]
        public void OneFieldCards(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        [DataRow(BCardEffect.EnemyElementResistanceAllIncreased, nameof(CombatStats.EnemyDarkResistance), 10)]
        [DataRow(BCardEffect.EnemyElementResistanceAllDecreased, nameof(CombatStats.EnemyFireResistance), -10)]
        [DataRow(BCardEffect.EnemyElementResistanceFireIncreased, nameof(CombatStats.EnemyFireResistance), 10)]
        [DataRow(BCardEffect.EnemyElementResistanceFireDecreased, nameof(CombatStats.EnemyFireResistance), -10)]
        [DataRow(BCardEffect.EnemyElementResistanceWaterIncreased, nameof(CombatStats.EnemyWaterResistance), 10)]
        [DataRow(BCardEffect.EnemyElementResistanceWaterDecreased, nameof(CombatStats.EnemyWaterResistance), -10)]
        [DataRow(BCardEffect.EnemyElementResistanceLightIncreased, nameof(CombatStats.EnemyLightResistance), 10)]
        [DataRow(BCardEffect.EnemyElementResistanceLightDecreased, nameof(CombatStats.EnemyLightResistance), -10)]
        [DataRow(BCardEffect.EnemyElementResistanceDarkIncreased, nameof(CombatStats.EnemyDarkResistance), 10)]
        [DataRow(BCardEffect.EnemyElementResistanceDarkDecreased, nameof(CombatStats.EnemyDarkResistance), -10)]
        [DataRow(BCardEffect.ElementResistanceAllDecreased, nameof(CombatStats.LightResistance), -10)]
        [DataRow(BCardEffect.ElementResistanceWaterDecreased, nameof(CombatStats.WaterResistance), -10)]
        [DataRow(BCardEffect.ElementResistanceLightIncreased, nameof(CombatStats.LightResistance), 10)]
        [DataRow(BCardEffect.ElementResistanceLightDecreased, nameof(CombatStats.LightResistance), -10)]
        [DataRow(BCardEffect.ElementResistanceDarkIncreased, nameof(CombatStats.DarkResistance), 10)]
        [DataRow(BCardEffect.ElementResistanceDarkDecreased, nameof(CombatStats.DarkResistance), -10)]
        [DataRow(BCardEffect.ElementResistancePercentageIncreaseAllElementsRes, nameof(CombatStats.WaterResistancePercent), 10)]
        [DataRow(BCardEffect.ElementResistancePercentageDecreaseAllElementsRes, nameof(CombatStats.DarkResistancePercent), -10)]
        [DataRow(BCardEffect.ElementResistancePercentageIncreaseFireRes, nameof(CombatStats.FireResistancePercent), 10)]
        [DataRow(BCardEffect.ElementResistancePercentageDecreaseFireRes, nameof(CombatStats.FireResistancePercent), -10)]
        [DataRow(BCardEffect.ElementResistancePercentageIncreaseWaterRes, nameof(CombatStats.WaterResistancePercent), 10)]
        [DataRow(BCardEffect.ElementResistancePercentageDecreaseWaterRes, nameof(CombatStats.WaterResistancePercent), -10)]
        [DataRow(BCardEffect.ElementResistancePercentageIncreaseLightRes, nameof(CombatStats.LightResistancePercent), 10)]
        [DataRow(BCardEffect.ElementResistancePercentageDecreaseLightRes, nameof(CombatStats.LightResistancePercent), -10)]
        [DataRow(BCardEffect.ElementResistancePercentageIncreaseDarkRes, nameof(CombatStats.DarkResistancePercent), 10)]
        [DataRow(BCardEffect.ElementResistancePercentageDecreaseDarkRes, nameof(CombatStats.DarkResistancePercent), -10)]
        public void ResistanceCards(BCardEffect effect, string property, int expected)
        {
            Assert.AreEqual(expected, Read(StatsWith(Card(effect)), property));
        }

        // The monster is fire: an element card for any other element adds nothing.
        [TestMethod]
        [DataRow(BCardEffect.ElementAllIncreased, 10)]
        [DataRow(BCardEffect.ElementAllDecreased, -10)]
        [DataRow(BCardEffect.ElementFireIncreased, 10)]
        [DataRow(BCardEffect.ElementFireDecreased, -10)]
        [DataRow(BCardEffect.IncreaseDamageFireIncreased, 10)]
        [DataRow(BCardEffect.IncreaseDamageFireDecreased, -10)]
        [DataRow(BCardEffect.ElementWaterIncreased, 0)]
        [DataRow(BCardEffect.ElementWaterDecreased, 0)]
        [DataRow(BCardEffect.ElementLightIncreased, 0)]
        [DataRow(BCardEffect.ElementLightDecreased, 0)]
        [DataRow(BCardEffect.ElementDarkIncreased, 0)]
        [DataRow(BCardEffect.ElementDarkDecreased, 0)]
        [DataRow(BCardEffect.IncreaseDamageWaterIncreased, 0)]
        [DataRow(BCardEffect.IncreaseDamageLightDecreased, 0)]
        [DataRow(BCardEffect.IncreaseDamageDarkIncreased, 0)]
        public void ElementCardsOnlyCountForTheBearersElement(BCardEffect effect, int expected)
        {
            Assert.AreEqual(expected, StatsWith(Card(effect)).ElementalAttack);
        }

        [TestMethod]
        [DataRow((byte)2, BCardEffect.ElementWaterIncreased, 10)]
        [DataRow((byte)2, BCardEffect.ElementWaterDecreased, -10)]
        [DataRow((byte)2, BCardEffect.IncreaseDamageWaterIncreased, 10)]
        [DataRow((byte)2, BCardEffect.IncreaseDamageWaterDecreased, -10)]
        [DataRow((byte)2, BCardEffect.ElementFireIncreased, 0)]
        [DataRow((byte)3, BCardEffect.ElementLightIncreased, 10)]
        [DataRow((byte)3, BCardEffect.ElementLightDecreased, -10)]
        [DataRow((byte)3, BCardEffect.IncreaseDamageLightIncreased, 10)]
        [DataRow((byte)3, BCardEffect.IncreaseDamageLightDecreased, -10)]
        [DataRow((byte)3, BCardEffect.ElementDarkIncreased, 0)]
        [DataRow((byte)4, BCardEffect.ElementDarkIncreased, 10)]
        [DataRow((byte)4, BCardEffect.ElementDarkDecreased, -10)]
        [DataRow((byte)4, BCardEffect.IncreaseDamageDarkIncreased, 10)]
        [DataRow((byte)4, BCardEffect.IncreaseDamageDarkDecreased, -10)]
        [DataRow((byte)4, BCardEffect.ElementAllIncreased, 10)]
        [DataRow((byte)0, BCardEffect.ElementAllIncreased, 10)]
        [DataRow((byte)0, BCardEffect.ElementFireIncreased, 0)]
        public void ElementCardsFollowEachElement(byte element, BCardEffect effect, int expected)
        {
            Assert.AreEqual(expected, StatsOf(element, Card(effect)).ElementalAttack);
        }

        [TestMethod]
        [DataRow((byte)2, BCardEffect.ElementPercentageIncreaseWaterElement, 10)]
        [DataRow((byte)2, BCardEffect.ElementPercentageDecreaseWaterElement, -10)]
        [DataRow((byte)2, BCardEffect.ElementPercentageIncreaseFireElement, 0)]
        [DataRow((byte)3, BCardEffect.ElementPercentageIncreaseLightElement, 10)]
        [DataRow((byte)3, BCardEffect.ElementPercentageDecreaseLightElement, -10)]
        [DataRow((byte)4, BCardEffect.ElementPercentageIncreaseShadowElement, 10)]
        [DataRow((byte)4, BCardEffect.ElementPercentageDecreaseShadowElement, -10)]
        [DataRow((byte)4, BCardEffect.ElementPercentageIncreaseLightElement, 0)]
        [DataRow((byte)0, BCardEffect.ElementPercentageIncreaseAllElements, 10)]
        [DataRow((byte)0, BCardEffect.ElementPercentageIncreaseFireElement, 0)]
        public void ElementPercentageCardsFollowEachElement(byte element, BCardEffect effect, int expected)
        {
            Assert.AreEqual(expected, StatsOf(element, Card(effect)).ElementPercent);
        }

        [TestMethod]
        [DataRow(BCardEffect.ElementPercentageIncreaseAllElements, 10)]
        [DataRow(BCardEffect.ElementPercentageDecreaseAllElements, -10)]
        [DataRow(BCardEffect.ElementPercentageIncreaseFireElement, 10)]
        [DataRow(BCardEffect.ElementPercentageDecreaseFireElement, -10)]
        [DataRow(BCardEffect.ElementPercentageIncreaseWaterElement, 0)]
        [DataRow(BCardEffect.ElementPercentageDecreaseWaterElement, 0)]
        [DataRow(BCardEffect.ElementPercentageIncreaseLightElement, 0)]
        [DataRow(BCardEffect.ElementPercentageDecreaseLightElement, 0)]
        [DataRow(BCardEffect.ElementPercentageIncreaseShadowElement, 0)]
        [DataRow(BCardEffect.ElementPercentageDecreaseShadowElement, 0)]
        public void ElementPercentageCardsOnlyCountForTheBearersElement(BCardEffect effect, int expected)
        {
            Assert.AreEqual(expected, StatsWith(Card(effect)).ElementPercent);
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialDefenceAllDefenceNullified, 0, 0, 0)]
        [DataRow(BCardEffect.SpecialDefenceMeleeDefenceNullified, 0, Defence, Defence)]
        [DataRow(BCardEffect.SpecialDefenceRangedDefenceNullified, Defence, 0, Defence)]
        [DataRow(BCardEffect.SpecialDefenceMagicDefenceNullified, Defence, Defence, 0)]
        public void NullifiedDefenceDropsToZero(BCardEffect effect, int melee, int ranged, int magic)
        {
            var stats = StatsWith(Card(effect));

            Assert.AreEqual(melee, stats.Defence);
            Assert.AreEqual(ranged, stats.DistanceDefence);
            Assert.AreEqual(magic, stats.MagicDefence);
        }

        [TestMethod]
        public void AWeakenedArmourCountsAsNotUpgradedWhateverRaisesIt()
        {
            var stats = StatsWith(Card(BCardEffect.CalculatingLevelCalculatedDefenceLevel), Card(BCardEffect.DefenceDefenceLevelIncreased));

            Assert.AreEqual(0, stats.DefenceUpgrade);
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialActionsHide, nameof(CombatStats.IsHidden))]
        [DataRow(BCardEffect.FalconSkillHide, nameof(CombatStats.IsHidden))]
        [DataRow(BCardEffect.SpecialDefenceNoDefence, nameof(CombatStats.CannotDodge))]
        [DataRow(BCardEffect.SpecialAttackFailIfMiss, nameof(CombatStats.PhysicalAttacksMiss))]
        [DataRow(BCardEffect.GuarantedDodgeRangedAttackNoPenalty, nameof(CombatStats.NoCloseRangePenalty))]
        [DataRow(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoDeath, nameof(CombatStats.CannotDie))]
        [DataRow(BCardEffect.HideBarrelSkillNoHpConsumption, nameof(CombatStats.KeepsHp))]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFrom, nameof(CombatStats.KeepsHp))]
        [DataRow(BCardEffect.TauntSkillReflectsMaximumDamageFromNegated, nameof(CombatStats.KeepsHp))]
        [DataRow(BCardEffect.DamageConvertingSkillReflectMaximumReceivedDamage, nameof(CombatStats.KeepsHp))]
        [DataRow(BCardEffect.SummonedMonsterAttackNoHpMpConsumption, nameof(CombatStats.KeepsHp))]
        [DataRow(BCardEffect.TimeCircleSkillsDisableHpConsumption, nameof(CombatStats.HpLocked))]
        [DataRow(BCardEffect.NoDefeatAndNoDamageTransferAttackPower, nameof(CombatStats.AbsorbsBlows))]
        [DataRow(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill, nameof(CombatStats.CannotKill))]
        [DataRow(BCardEffect.MoraleIgnoreEnemyMorale, nameof(CombatStats.IgnoresEnemyMorale))]
        public void SwitchCardsTurnTheirFlagOn(BCardEffect effect, string property)
        {
            Assert.AreEqual(true, Read(StatsWith(Card(effect)), property));
        }

        [TestMethod]
        public void TheNegatedHalfCancelsTheNoPenaltyCard()
        {
            var stats = StatsWith(Card(BCardEffect.GuarantedDodgeRangedAttackNoPenalty),
                Card(BCardEffect.GuarantedDodgeRangedAttackNoPenaltyNegated));

            Assert.IsFalse(stats.NoCloseRangePenalty);
        }

        [TestMethod]
        public void TheNegatedHalfCancelsIgnoringEnemyMorale()
        {
            var stats = StatsWith(Card(BCardEffect.MoraleIgnoreEnemyMorale), Card(BCardEffect.MoraleIgnoreEnemyMoraleNegated));

            Assert.IsFalse(stats.IgnoresEnemyMorale);
        }

        [TestMethod]
        public void ALockedMoraleIgnoresMoraleCards()
        {
            var stats = StatsWith(Card(BCardEffect.MoraleLockMorale), Card(BCardEffect.MoraleMoraleIncreased));

            Assert.AreEqual(1, stats.Morale);
        }

        [TestMethod]
        public void UnlockingMoraleLetsMoraleCardsCountAgain()
        {
            var stats = StatsWith(Card(BCardEffect.MoraleLockMorale), Card(BCardEffect.MoraleLockMoraleNegated),
                Card(BCardEffect.MoraleMoraleIncreased));

            Assert.AreEqual(11, stats.Morale);
        }

        [TestMethod]
        public void AttackFromMagicDefenceAddsAShareOfIt()
        {
            var stats = StatsWith(Card(BCardEffect.IncreaseAttackByMagicRes));

            Assert.AreEqual(Attack + Defence / 10, stats.MinHit);
            Assert.AreEqual(Attack + Defence / 10, stats.MinDistance);
        }

        [TestMethod]
        public void SurroundingDamageAddsTheChanceAndKeepsTheWidestRadius()
        {
            var stats = StatsWith(
                new BCardDto { Type = BCardEffect.SpecialDamageAndExplosionsSurroundingDamage.Type(), SubType = BCardEffect.SpecialDamageAndExplosionsSurroundingDamage.SubType(), FirstData = 10, SecondData = 2 },
                new BCardDto { Type = BCardEffect.SpecialDamageAndExplosionsSurroundingDamage.Type(), SubType = BCardEffect.SpecialDamageAndExplosionsSurroundingDamage.SubType(), FirstData = 5, SecondData = 4 });

            Assert.AreEqual(15, stats.SurroundingDamageChance);
            Assert.AreEqual(4, stats.SurroundingDamageRadius);
        }

        [TestMethod]
        public void ALevelScaledCardMultipliesByTheBearersLevel()
        {
            var card = Card(BCardEffect.AttackPowerAllAttacksIncreased, 3);
            card.IsLevelScaled = true;

            Assert.AreEqual(Attack + 3, StatsWith(card).MinHit, "the monster is level 1");
        }
    }
}
