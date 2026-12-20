//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class FactionMonsterTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        public async Task AGuardianLeavesItsOwnSideAlone()
        {
            var angel = await PlayerOf(FactionType.Angel);

            Assert.IsFalse(GameObject.Services.BattleService.BattleService.CanAttack(Guardian(FactionType.Angel), angel));
        }

        [TestMethod]
        public async Task AGuardianFightsTheOtherSide()
        {
            var demon = await PlayerOf(FactionType.Demon);

            Assert.IsTrue(GameObject.Services.BattleService.BattleService.CanAttack(Guardian(FactionType.Angel), demon));
        }

        [TestMethod]
        public async Task APlayerCannotAttackTheirOwnSidesGuardian()
        {
            var angel = await PlayerOf(FactionType.Angel);

            Assert.IsFalse(GameObject.Services.BattleService.BattleService.CanAttack(angel, Guardian(FactionType.Angel)));
        }

        [TestMethod]
        public async Task AMonsterOfNoSideFightsEveryone()
        {
            var angel = await PlayerOf(FactionType.Angel);

            Assert.IsTrue(GameObject.Services.BattleService.BattleService.CanAttack(Guardian(FactionType.Neutral), angel));
        }

        [TestMethod]
        public void AMonsterTakesItsSideFromItsData()
        {
            Assert.AreEqual(FactionType.Demon, Guardian(FactionType.Demon).Faction);
        }

        private async Task<PlayerComponentBundle> PlayerOf(FactionType faction)
        {
            var session = await World.CreateSessionAsync();
            session.Character.Faction = faction;
            return session.Character;
        }

        private MonsterComponentBundle Guardian(FactionType faction) =>
            World.GetBaseMap(TestWorld.TestMapId).SpawnMonster(
                new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 100, Level = 99, IsHostile = true, Faction = faction },
                1, 1, isMoving: false);
    }
}
