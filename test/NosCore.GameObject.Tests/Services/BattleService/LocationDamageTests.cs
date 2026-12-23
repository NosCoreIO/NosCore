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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class LocationDamageTests
    {
        private TestWorld World;
        private PlayerComponentBundle Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Character = (await World.CreateSessionAsync()).Character;
            Character.MapInstance.MapInstanceType = MapInstanceType.BaseMapInstance;
            Character.MapInstance.IsAct4 = false;
        }

        private int MonsterDamageWith(BCardEffect effect, int first, int second = 0) =>
            StatsWith(effect, first, second).MonsterDamagePercent;

        private CombatStats StatsWith(BCardEffect effect, int first, int second = 0)
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, new[]
                {
                    new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second },
                }),
            });
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            return BattleStats.Provider(buffs.Object, equipment.Object).GetStats(Character);
        }

        [TestMethod]
        public void TheRaidBonusOnlyCountsInARaid()
        {
            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.RaidAttackIncreased, 3));

            Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;

            Assert.AreEqual(3, MonsterDamageWith(BCardEffect.RaidAttackIncreased, 3));
        }

        [TestMethod]
        public void ANamedRaidsBonusOnlyCountsInThatRaid()
        {
            Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;
            Character.MapInstance.RaidNumber = 1;

            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.NamedRaidAndHardcoreAttack, 0, 20));

            Character.MapInstance.RaidNumber = 0;

            Assert.AreEqual(20, MonsterDamageWith(BCardEffect.NamedRaidAndHardcoreAttack, 0, 20));
        }

        [TestMethod]
        public void TheLandOfDeathShareOnlyCountsInTheLandOfDeath()
        {
            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.IncreaseDamageVsSealed, 10, 5));

            Character.MapInstance.MapInstanceType = MapInstanceType.LodInstance;

            Assert.AreEqual(5, MonsterDamageWith(BCardEffect.IncreaseDamageVsSealed, 10, 5));
        }

        [TestMethod]
        public void TheGlacernonShareOnlyCountsInGlacernon()
        {
            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters, 10, 5));

            Character.MapInstance.IsAct4 = true;

            Assert.AreEqual(5, MonsterDamageWith(BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters, 10, 5));
        }

        [TestMethod]
        public void TheLandOfDeathMonsterBonusOnlyCountsInTheLandOfDeath()
        {
            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.IncreaseDamageToLODMonster, 8));

            Character.MapInstance.MapInstanceType = MapInstanceType.LodInstance;

            Assert.AreEqual(8, MonsterDamageWith(BCardEffect.IncreaseDamageToLODMonster, 8));
            Assert.AreEqual(-8, MonsterDamageWith(BCardEffect.DecreaseDamageToLODMonster, 8));
        }

        [TestMethod]
        public void TheSealedVesselAndGlacernonCardCountsItsGlacernonShareInGlacernon()
        {
            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.AttackInSealedVesselsAndGlacernon, 10, 5));

            Character.MapInstance.IsAct4 = true;

            Assert.AreEqual(5, MonsterDamageWith(BCardEffect.AttackInSealedVesselsAndGlacernon, 10, 5));
            Assert.AreEqual(-5, MonsterDamageWith(BCardEffect.AttackReducedInSealedVesselsAndGlacernon, 10, 5));
        }

        [TestMethod]
        public void TheSealedVesselShareCountsOutsideAnyInstance()
        {
            Assert.AreEqual(10, StatsWith(BCardEffect.IncreaseDamageVsSealed, 10, 5).SealedVesselDamagePercent);
            Assert.AreEqual(10, StatsWith(BCardEffect.IncreaseDamageToSealed, 10).SealedVesselDamagePercent);
            Assert.AreEqual(10, StatsWith(BCardEffect.IncreaseDamageVsSealedAndGlacernonMonsters, 10, 5).SealedVesselDamagePercent);
            Assert.AreEqual(10, StatsWith(BCardEffect.AttackInSealedVesselsAndGlacernon, 10, 5).SealedVesselDamagePercent);
            Assert.AreEqual(-10, StatsWith(BCardEffect.AttackReducedInSealedVesselsAndGlacernon, 10, 5).SealedVesselDamagePercent);
            Assert.AreEqual(0, StatsWith(BCardEffect.RaidAttackIncreased, 10).SealedVesselDamagePercent);
        }

        [TestMethod]
        public void HardcoreRaidBonusesOnlyCountInAHardcoreRaid()
        {
            Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;
            var defence = StatsWith(BCardEffect.AllHardcoreRaidsDefence, 0).Defence;
            Assert.IsTrue(defence > 0);

            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.AllHardcoreRaidsAttack, 12));
            Assert.AreEqual(defence, StatsWith(BCardEffect.AllHardcoreRaidsDefence, 50).Defence);

            Character.Group.IsHardcore = true;

            Assert.AreEqual(12, MonsterDamageWith(BCardEffect.AllHardcoreRaidsAttack, 12));
            Assert.AreEqual(defence + defence * 50 / 100, StatsWith(BCardEffect.AllHardcoreRaidsDefence, 50).Defence);
        }

        [TestMethod]
        public void RainbowBlessingRaisesPvpAttackOnlyInTheRainbowBattle()
        {
            Assert.AreEqual(0, StatsWith(BCardEffect.RainbowBattleDamageAndSpeedBoost, 10, 2).PvpAttackPercent);

            Character.MapInstance.MapInstanceType = MapInstanceType.RainbowBattleInstance;

            Assert.AreEqual(10, StatsWith(BCardEffect.RainbowBattleDamageAndSpeedBoost, 10, 2).PvpAttackPercent);
            Assert.AreEqual(-10, StatsWith(BCardEffect.RainbowBattleDamageAndSpeedReduced, 10, 2).PvpAttackPercent);
        }

        [TestMethod]
        public void GlacernonPvpBonusesOnlyCountInGlacernon()
        {
            Assert.AreEqual(0, StatsWith(BCardEffect.GlacernonPvpAttackIncreased, 40).PvpAttackPercent);
            Assert.AreEqual(0, StatsWith(BCardEffect.GlacernonPvpDamageTakenReduced, 10).PvpDefencePercent);

            Character.MapInstance.IsAct4 = true;

            Assert.AreEqual(40, StatsWith(BCardEffect.GlacernonPvpAttackIncreased, 40).PvpAttackPercent);
            Assert.AreEqual(10, StatsWith(BCardEffect.GlacernonPvpDamageTakenReduced, 10).PvpDefencePercent);
        }

        [TestMethod]
        public void TheActBonusesOnlyCountOnTheirOwnAct()
        {
            Character.MapInstance.ExpansionAct = 9;

            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.DodgeAndDefencePercentAct8MonsterDamageIncreased, 10));
            Assert.AreEqual(10, MonsterDamageWith(BCardEffect.Act9MonsterDamageIncreased, 10));
            Assert.AreEqual(4, StatsWith(BCardEffect.Act9MonsterDamageTakenReduced, 4).MonsterDamageTakenReducedPercent);
        }

        [TestMethod]
        [DataRow(BCardEffect.DodgeAndDefencePercentAct8MonsterDamageTakenReduced, (byte)8)]
        [DataRow(BCardEffect.Act9MonsterDamageTakenReduced, (byte)9)]
        [DataRow(BCardEffect.Act10MonsterDamageTakenReduced, (byte)10)]
        public void EachActsDamageTakenCardOnlyCountsInThatAct(BCardEffect effect, byte act)
        {
            Character.MapInstance.ExpansionAct = (byte)(act == 10 ? 8 : act + 1);
            Assert.AreEqual(0, StatsWith(effect, 4).MonsterDamageTakenReducedPercent);

            Character.MapInstance.ExpansionAct = act;
            Assert.AreEqual(4, StatsWith(effect, 4).MonsterDamageTakenReducedPercent);

            Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;
            Assert.AreEqual(0, StatsWith(effect, 4).MonsterDamageTakenReducedPercent);
        }

        [TestMethod]
        public void GlacernonPvpPenaltiesAndDamageCardsCountInGlacernon()
        {
            Assert.AreEqual(0, StatsWith(BCardEffect.GlacernonPvpAttackReduced, 20).PvpAttackPercent);
            Assert.AreEqual(0, StatsWith(BCardEffect.GlacernonPvpDamageIncreased, 15).PvpAttackPercent);

            Character.MapInstance.IsAct4 = true;

            Assert.AreEqual(-20, StatsWith(BCardEffect.GlacernonPvpAttackReduced, 20).PvpAttackPercent);
            Assert.AreEqual(15, StatsWith(BCardEffect.GlacernonPvpDamageIncreased, 15).PvpAttackPercent);
        }

        [TestMethod]
        public void TheActBonusesSkipRaids()
        {
            Character.MapInstance.ExpansionAct = 10;
            Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;

            Assert.AreEqual(0, MonsterDamageWith(BCardEffect.Act10MonsterDamageIncreased, 10));
        }
    }
}
