//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Systems
{
    [TestClass]
    public class RegenerationSystemTests
    {
        private TestWorld World;
        private ClientSession _session;
        private readonly RegenerationSystem _system = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Hp = 1;
        }

        [TestMethod]
        public void SittingAndStandingPlayersAreDueEveryTwoSeconds()
        {
            _session.Character.IsSitting = true;
            FindDue();

            World.Clock.Advance(Duration.FromMilliseconds(1500));
            Assert.AreEqual(0, FindDue().Count);
            World.Clock.Advance(Duration.FromMilliseconds(500));
            Assert.AreEqual(1, FindDue().Count);

            _session.Character.IsSitting = false;
            World.Clock.Advance(Duration.FromSeconds(2));
            Assert.AreEqual(1, FindDue().Count);
        }

        [TestMethod]
        public void DeadPlayersAreNeverDue()
        {
            _session.Character.IsAlive = false;
            FindDue();
            World.Clock.Advance(Duration.FromSeconds(10));
            Assert.AreEqual(0, FindDue().Count);
        }

        [TestMethod]
        public void NpcsRegainAHundredthOfTheirHpEveryTwoSecondsAlsoWhileTheyAreHit()
        {
            var npc = SpawnNpc(3576);
            npc.Hp = 1000;
            RegenerateNpcs();

            World.Clock.Advance(Duration.FromMilliseconds(1500));
            RegenerateNpcs();
            Assert.AreEqual(1000, npc.Hp);

            npc.LastDamaged = World.Clock.GetCurrentInstant();
            World.Clock.Advance(Duration.FromMilliseconds(500));
            RegenerateNpcs();
            Assert.AreEqual(1035, npc.Hp);

            npc.Hp = 3570;
            World.Clock.Advance(Duration.FromSeconds(2));
            RegenerateNpcs();
            Assert.AreEqual(3576, npc.Hp);
        }

        [TestMethod]
        public void DeadNpcsAndMonstersRegainNothing()
        {
            var npc = SpawnNpc(1000);
            npc.Hp = 0;
            npc.IsAlive = false;
            var map = _session.Character.MapInstance;
            var monster = new MonsterComponentBundle(map.EcsWorld.CreateMonster(302, new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000 }, map,
                12, 14, 2, 12, 14, false, false, false), map.EcsWorld);
            monster.Hp = 10;
            RegenerateNpcs();
            World.Clock.Advance(Duration.FromSeconds(2));
            RegenerateNpcs();

            Assert.AreEqual(0, npc.Hp);
            Assert.AreEqual(10, monster.Hp);
        }

        [TestMethod]
        [DataRow(true, 500, true, 600)]
        [DataRow(true, 4950, true, 5000)]
        [DataRow(false, 500, true, 500)]
        [DataRow(true, 500, false, 500)]
        public void AFlaggedMonsterRegainsAFiftiethOfItsMpEveryTwoSeconds(bool flagged, int mp, bool alive, int expected)
        {
            var world = _session.Character.MapInstance.EcsWorld;
            var monster = new MonsterComponentBundle(world.CreateMonster(302,
                new NpcMonsterDto { NpcMonsterVNum = 284, MaxHp = 1000, MaxMp = 5000, RegenerateHpOverTime = flagged }, _session.Character.MapInstance,
                12, 14, 2, 12, 14, false, false, false), world);
            monster.Hp = 10;
            monster.Mp = mp;
            monster.IsAlive = alive;
            RegenerateMonsters();

            World.Clock.Advance(Duration.FromMilliseconds(1500));
            RegenerateMonsters();
            Assert.AreEqual(mp, monster.Mp);

            World.Clock.Advance(Duration.FromMilliseconds(500));
            RegenerateMonsters();
            Assert.AreEqual((10, expected), (monster.Hp, monster.Mp));
        }

        private void RegenerateMonsters() =>
            _system.RegenerateMonsters(_session.Character.MapInstance.EcsWorld, World.Clock.GetCurrentInstant());

        private NpcComponentBundle SpawnNpc(int maxHp)
        {
            var map = _session.Character.MapInstance;
            return new NpcComponentBundle(map.EcsWorld.CreateNpc(301, new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = maxHp }, map,
                12, 14, 2, 12, 14, false, false, null, 0, 0, null), map.EcsWorld);
        }

        private void RegenerateNpcs() =>
            _system.RegenerateNpcs(_session.Character.MapInstance.EcsWorld, World.Clock.GetCurrentInstant());

        private List<Entity> FindDue()
        {
            var due = new List<Entity>();
            _system.FindDue(_session.Character.MapInstance.EcsWorld, World.Clock.GetCurrentInstant(), due);
            return due;
        }
    }
}
