//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DefenceNullifiedTests
    {
        private static BCardDto Card(BCardEffect effect, short first = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first };

        private static CombatStats StatsWith(params BCardDto[] bCards)
        {
            var monster = new NpcMonsterDto
            {
                CloseDefence = 100,
                DistanceDefence = 200,
                MagicDefence = 300,
                DefenceDodge = 40,
                DamageMinimum = 50,
                DamageMaximum = 50,
                Element = 1,
                ElementRate = 10
            };

            return MonsterUnderBuff.Stats(monster, bCards, cardId: 69, buffType: BuffType.Bad);
        }

        [TestMethod]
        public void AllDefenceNullifiedRemovesEveryDefence()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialDefenceAllDefenceNullified));

            Assert.AreEqual(0, stats.Defence);
            Assert.AreEqual(0, stats.DistanceDefence);
            Assert.AreEqual(0, stats.MagicDefence);
        }

        [TestMethod]
        public void AllDefenceNullifiedOutweighsADefenceBonus()
        {
            var stats = StatsWith(
                Card(BCardEffect.SpecialDefenceAllDefenceNullified),
                Card(BCardEffect.DodgeAndDefencePercentDefenceIncreased, 50));

            Assert.AreEqual(0, stats.Defence);
        }

        [TestMethod]
        public void AllDefenceNullifiedLeavesDodgeAlone()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialDefenceAllDefenceNullified));

            Assert.AreEqual(40, stats.DefenceDodge);
        }

        [TestMethod]
        public void MeleeDefenceNullifiedRemovesOnlyMeleeDefence()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialDefenceMeleeDefenceNullified));

            Assert.AreEqual(0, stats.Defence);
            Assert.AreEqual(200, stats.DistanceDefence);
            Assert.AreEqual(300, stats.MagicDefence);
        }

        [TestMethod]
        public void RangedDefenceNullifiedRemovesOnlyRangedDefence()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialDefenceRangedDefenceNullified));

            Assert.AreEqual(100, stats.Defence);
            Assert.AreEqual(0, stats.DistanceDefence);
            Assert.AreEqual(300, stats.MagicDefence);
        }

        [TestMethod]
        public void MagicDefenceNullifiedRemovesOnlyMagicDefence()
        {
            var stats = StatsWith(Card(BCardEffect.SpecialDefenceMagicDefenceNullified));

            Assert.AreEqual(100, stats.Defence);
            Assert.AreEqual(200, stats.DistanceDefence);
            Assert.AreEqual(0, stats.MagicDefence);
        }

        [TestMethod]
        public void NoDefenceTakesAwayDodging()
        {
            Assert.IsFalse(StatsWith().CannotDodge);
            Assert.IsTrue(StatsWith(Card(BCardEffect.SpecialDefenceNoDefence)).CannotDodge);
        }

        [TestMethod]
        public void TheNoDefeatCardsKeepTheBearerAliveAndItsVictimsToo()
        {
            Assert.IsFalse(StatsWith().CannotDie);
            Assert.IsFalse(StatsWith().CannotKill);
            Assert.IsTrue(StatsWith(Card(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoDeath)).CannotDie);
            Assert.IsTrue(StatsWith(Card(BCardEffect.NoDefeatAndNoDamageDecreaseHpNoKill)).CannotKill);
        }

        [TestMethod]
        public void AnElementIncreaseOfTheBearersElementRaisesItsElementalAttack()
        {
            var stats = StatsWith(
                Card(BCardEffect.IncreaseDamageFireIncreased, 30),
                Card(BCardEffect.IncreaseDamageFireDecreased, 5));

            Assert.AreEqual(25, stats.ElementalAttack);
        }

        [TestMethod]
        public void AnElementIncreaseOfAnotherElementDoesNothing()
        {
            var stats = StatsWith(Card(BCardEffect.IncreaseDamageWaterIncreased, 30));

            Assert.AreEqual(10, stats.ElementRate);
        }

        [TestMethod]
        public void AlwaysAndNeverCriticalBecomeOverrides()
        {
            Assert.IsNull(StatsWith().CriticalChanceOverride);
            Assert.AreEqual(100, StatsWith(Card(BCardEffect.SpecialCriticalAlwaysInflict)).CriticalChanceOverride);
            Assert.AreEqual(25, StatsWith(Card(BCardEffect.SpecialCriticalInflictingChancePercent, 25)).CriticalChanceOverride);
            Assert.AreEqual(100, StatsWith(Card(BCardEffect.SpecialCriticalAlwaysReceives)).CriticalReceivedChanceOverride);
            Assert.AreEqual(40, StatsWith(Card(BCardEffect.SpecialCriticalReceivingChancePercent, 40)).CriticalReceivedChanceOverride);
        }

        [TestMethod]
        public void NeverCriticalOutweighsAlwaysOnTheSameEntity()
        {
            var stats = StatsWith(
                Card(BCardEffect.SpecialCriticalNeverInflict),
                Card(BCardEffect.SpecialCriticalAlwaysInflict),
                Card(BCardEffect.SpecialCriticalAlwaysReceives),
                Card(BCardEffect.SpecialCriticalNeverReceives));

            Assert.AreEqual(0, stats.CriticalChanceOverride);
            Assert.AreEqual(0, stats.CriticalReceivedChanceOverride);
        }

        [TestMethod]
        public void WithoutTheEffectDefenceStays()
        {
            var stats = StatsWith();

            Assert.AreEqual(100, stats.Defence);
        }
    }
}
