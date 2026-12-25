//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Raised defences worked out of packet traces: about 91 and 141 for monster 284 against ranged and magic hits,
    // 128 for monster 104 and 225 for monster 282 against ranged ones.
    [TestClass]
    public class OwnArmourTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        [TestMethod]
        [DataRow((byte)1, (byte)55, 40, -50, 20, 164, 91, 142)]
        [DataRow((byte)0, (byte)47, 12, 8, 0, 120, 130, 106)]
        [DataRow((byte)1, (byte)40, 80, 120, 150, 173, 226, 241)]
        public void AMonstersArmourIsItsDefenceWithoutTheShareOfItsRaceAndLevel(byte race, byte level,
            int closeBonus, int distanceBonus, int magicBonus, int close, int distance, int magic)
        {
            var curves = World.Create<IMonsterStatService>();
            var monster = World.GetBaseMap(TestWorld.TestMapId).SpawnMonster(new NpcMonsterDto
            {
                NpcMonsterVNum = 1,
                Race = race,
                Level = level,
                MaxHp = 100,
                CloseDefence = (short)(curves.GetCloseDefence(race, level, level) + closeBonus),
                DistanceDefence = (short)(curves.GetDistanceDefence(race, level, level) + distanceBonus),
                MagicDefence = (short)(curves.GetMagicDefence(race, level, level) + magicBonus),
            }, 1, 1, false);

            var stats = World.Create<BattleStatsProvider>().GetStats(monster);

            Assert.AreEqual((close, distance, magic), (stats.ArmourDefence, stats.ArmourDistanceDefence, stats.ArmourMagicDefence));
        }
    }
}
