//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // What a skill carries for its own hit.
    [TestClass]
    public class SkillOwnHitTests
    {
        private static readonly CombatStats Caster = new()
        {
            Level = 50, HitRate = 10, DistanceRate = 20, GuaranteedHitChance = 5, PvpAttackPercent = 3, EnemyDarkResistance = -4,
        };

        private static CombatStats With(CombatStats caster, BCardEffect effect, int first, int second = 0) =>
            BattleStatsProvider.ForSkill(caster, new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0,
                CastEffect: 0, Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 1, TargetRange: 0, TargetType: 0,
                Element: 0, MpCost: 0,
                BCards: [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second }]));

        [TestMethod]
        public void AChanceThatEveryAttackHitsCountsForTheSkill() =>
            Assert.AreEqual(100, With(Caster, BCardEffect.GuarantedDodgeRangedAttackAttackHitChance, 95).GuaranteedHitChance);

        [TestMethod]
        [DataRow(BCardEffect.TargetAllHitRateIncreased, 40, 50)]
        [DataRow(BCardEffect.TargetMeleeHitRateIncreased, 40, 20)]
        [DataRow(BCardEffect.TargetRangedHitRateIncreased, 10, 50)]
        public void HitRateIsAddedToTheProfileItNames(BCardEffect effect, int melee, int ranged)
        {
            var stats = With(Caster, effect, 30);

            Assert.AreEqual(melee, stats.HitRate);
            Assert.AreEqual(ranged, stats.DistanceRate);
        }

        [TestMethod]
        [DataRow(BCardEffect.EnemyElementResistanceAllDecreased, -20, -24)]
        [DataRow(BCardEffect.EnemyElementResistanceDarkDecreased, 0, -24)]
        public void TheEnemysResistanceDropsForTheHit(BCardEffect effect, int fire, int shadow)
        {
            var stats = With(Caster, effect, 20);

            Assert.AreEqual(fire, stats.EnemyFireResistance);
            Assert.AreEqual(shadow, stats.EnemyDarkResistance);
        }

        [TestMethod]
        public void ItsPvpBonusAddsToTheCasters() =>
            Assert.AreEqual(13, With(Caster, BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp, 10).PvpAttackPercent);

        [TestMethod]
        public void ItsChancesAreRolledBesideTheCasters()
        {
            var caster = Caster with { ChanceDamage = [new ChanceDamage(1, 2)], DefenceIgnoredChance = [new ChanceDamage(3, 4)] };

            CollectionAssert.AreEqual(new[] { new ChanceDamage(1, 2), new ChanceDamage(15, 100) },
                (With(caster, BCardEffect.CriticalDamageIncreasingPropability, 15, 100).ChanceDamage ?? []).ToList());
            CollectionAssert.AreEqual(new[] { new ChanceDamage(3, 4), new ChanceDamage(100, 30) },
                (With(caster, BCardEffect.StealBuffIgnoreDefenceChance, 100, 30).DefenceIgnoredChance ?? []).ToList());
            CollectionAssert.AreEqual(new[] { new ChanceDamage(10, 100) },
                (With(caster, BCardEffect.IncreaseDamageIncreasingPropability, 10, 100).AttackPowerChance ?? []).ToList());
        }

        [TestMethod]
        public void WhatOnlyItsBearerHoldsAddsNothingToTheHit() =>
            Assert.AreEqual(Caster with { CriticalChanceOverride = null }, With(Caster, BCardEffect.MoraleMoraleIncreased, 5));
    }
}
