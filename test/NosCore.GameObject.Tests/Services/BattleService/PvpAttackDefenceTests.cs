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
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class PvpAttackDefenceTests
    {
        private static BCardDto Card(BCardEffect effect, short first) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first };

        private static CombatStats StatsWith(params BCardDto[] bCards)
        {
            return MonsterUnderBuff.Stats(new NpcMonsterDto(), bCards);
        }

        [TestMethod]
        public void PvpBonusesAreSummed()
        {
            var stats = StatsWith(
                Card(BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp, 10),
                Card(BCardEffect.LeonaPassiveSkillAttackDecreasedInPvp, 3),
                Card(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp, 8));

            Assert.AreEqual(7, stats.PvpAttackPercent);
            Assert.AreEqual(8, stats.PvpDefencePercent);
        }

        [TestMethod]
        public void WithoutBonusesPvpDamageIsHalved()
        {
            Assert.AreEqual(500, DamageModifiers.PvpDamage(1000, StatsWith(), StatsWith()));
        }

        [TestMethod]
        public void TheWeakestBlowStillDoesDamageInPvp()
        {
            Assert.AreEqual(1, DamageModifiers.PvpDamage(1, StatsWith(), StatsWith()));
            Assert.AreEqual(0, DamageModifiers.PvpDamage(0, StatsWith(), StatsWith()));
        }

        [TestMethod]
        public void PvpAttackRaisesTheDamageDealt()
        {
            var attacker = StatsWith(Card(BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp, 20));

            Assert.AreEqual(600, DamageModifiers.PvpDamage(1000, attacker, StatsWith()));
        }

        [TestMethod]
        public void PvpDefenceLowersTheDamageTaken()
        {
            var defender = StatsWith(Card(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp, 20));

            Assert.AreEqual(400, DamageModifiers.PvpDamage(1000, StatsWith(), defender));
        }

        [TestMethod]
        public void AFactionBonusOnlyCountsOnPlayersOfThatFaction()
        {
            var attacker = StatsWith(Card(BCardEffect.IncreaseDamageVsAngelPlayers, 40));

            Assert.AreEqual(700, DamageModifiers.PvpDamage(1000, attacker, StatsWith() with { Faction = FactionType.Angel }));
            Assert.AreEqual(500, DamageModifiers.PvpDamage(1000, attacker, StatsWith() with { Faction = FactionType.Demon }));
            Assert.AreEqual(500, DamageModifiers.PvpDamage(1000, attacker, StatsWith()));
        }

        [TestMethod]
        public void PvpDodgeBonusesAreSummed()
        {
            var stats = StatsWith(Card(BCardEffect.PvpDodgeIncreased, 10), Card(BCardEffect.PvpDodgeReduced, 4));

            Assert.AreEqual(6, stats.PvpDodgePercent);
        }

        [TestMethod]
        public void PvpDefenceIsCapped()
        {
            var defender = StatsWith(Card(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp, 100));

            Assert.AreEqual(125, DamageModifiers.PvpDamage(1000, StatsWith(), defender));
        }
    }
}
