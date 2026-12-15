//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class HitsToKillMonsterTests
    {
        [TestMethod]
        public async Task AMonsterWhoseDataSetsItsHitsToKillDefendsWithThatCount()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var map = session.Character.MapInstance;
            var tooth = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9001, new NpcMonsterDto { NpcMonsterVNum = 2627, Level = 1, MaxHp = 2251, Midgard = 40 },
                    map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);

            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);

            var stats = BattleStats.Provider(buffs.Object, equipment.Object).GetStats(tooth);

            Assert.AreEqual(40, stats.HitsToKill);
        }

        [TestMethod]
        public async Task APetWhoseDataHoldsABlessingCardIsNotKilledByHitCount()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var map = session.Character.MapInstance;
            var monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9002, new NpcMonsterDto { NpcMonsterVNum = 687, Level = 1, MaxHp = 321, Midgard = -842 },
                    map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);

            Assert.AreEqual(0, BattleStats.Provider(buffs.Object, equipment.Object).GetStats(monster).HitsToKill);
        }
    }
}
