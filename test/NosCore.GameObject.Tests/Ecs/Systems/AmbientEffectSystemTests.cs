//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Systems
{
    [TestClass]
    public class AmbientEffectSystemTests
    {
        private TestWorld World;
        private MapInstance _map;
        private readonly AmbientEffectSystem _system = new();
        private readonly NpcMonsterDto _tower = new() { NpcMonsterVNum = 955, MaxHp = 100, Level = 1 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
        }

        [TestMethod]
        public void AnNpcPlaysItsAuraOncePerDelay()
        {
            _map.EcsWorld.CreateNpc(301, _tower, _map, 12, 14, 2, 12, 14, false, false, null, 857, 4750, null);

            var first = TakeDue();
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual(VisualType.Npc, first[0].EffectType);
            Assert.AreEqual(301, first[0].VisualEntityId);
            Assert.AreEqual(857, first[0].Id);

            World.Clock.Advance(Duration.FromMilliseconds(4000));
            Assert.AreEqual(0, TakeDue().Count);

            World.Clock.Advance(Duration.FromMilliseconds(750));
            Assert.AreEqual(1, TakeDue().Count);
        }

        [TestMethod]
        public void AnNpcWithoutAuraPlaysNothing()
        {
            _map.EcsWorld.CreateNpc(302, _tower, _map, 12, 14, 2, 12, 14, false, false, null, 0, 4750, null);

            Assert.AreEqual(0, TakeDue().Count);
        }

        [TestMethod]
        public void AMonsterPlaysItsAuraEveryFiveSeconds()
        {
            var witch = new NpcMonsterDto { NpcMonsterVNum = 2057, MaxHp = 100, Level = 1, EffectIdConstantly = 4764 };
            _map.EcsWorld.CreateMonster(303, witch, _map, 12, 14, 2, 12, 14, false, true, false);

            var first = TakeDue();
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual(VisualType.Monster, first[0].EffectType);
            Assert.AreEqual(303, first[0].VisualEntityId);
            Assert.AreEqual(4764, first[0].Id);

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, TakeDue().Count);

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(1, TakeDue().Count);
        }

        [TestMethod]
        public void AMonsterWithoutAuraPlaysNothing()
        {
            _map.EcsWorld.CreateMonster(304, _tower, _map, 12, 14, 2, 12, 14, false, true, false);

            Assert.AreEqual(0, TakeDue().Count);
        }

        [TestMethod]
        public void AMonsterATimeSpaceWaitsForPulsesItsMarkEveryFiveSeconds()
        {
            var entity = _map.EcsWorld.CreateMonster(305, _tower, _map, 12, 14, 2, 12, 14, false, true, false);
            new GameObject.Ecs.MonsterComponentBundle(entity, _map.EcsWorld).IsObjective = true;

            var first = TakeDue();
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual(VisualType.Monster, first[0].EffectType);
            Assert.AreEqual(305, first[0].VisualEntityId);
            Assert.AreEqual(824, first[0].Id);

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, TakeDue().Count);

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(1, TakeDue().Count);
        }

        [TestMethod]
        public void APetThatPicksUpShowsItEveryFiveSeconds()
        {
            var pet = TestMates.Pet(1);
            pet.CanPickUp = true;
            _map.EcsWorld.CreateMate(2000001, pet, _map, 12, 14, 2);

            var first = TakeDue();
            Assert.AreEqual(1, first.Count);
            Assert.AreEqual(VisualType.Npc, first[0].EffectType);
            Assert.AreEqual(2000001, first[0].VisualEntityId);
            Assert.AreEqual(3007, first[0].Id);

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, TakeDue().Count);

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(1, TakeDue().Count);
        }

        [TestMethod]
        public void APetThatDoesNotPickUpShowsNothing()
        {
            _map.EcsWorld.CreateMate(2000002, TestMates.Pet(1), _map, 12, 14, 2);

            Assert.AreEqual(0, TakeDue().Count);
        }

        [TestMethod]
        public async Task APlayersWornEffectPlaysEveryFiveSeconds()
        {
            var session = await World.CreateSessionAsync();
            session.Character.MapInstance = _map;
            session.Character.Effect = 852;

            var first = TakeDue().Single(p => p.EffectType == VisualType.Player);
            Assert.AreEqual(session.Character.CharacterId, first.VisualEntityId);
            Assert.AreEqual(852, first.Id);

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, TakeDue().Count(p => p.EffectType == VisualType.Player));

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(1, TakeDue().Count(p => p.EffectType == VisualType.Player));
        }

        [TestMethod]
        public async Task SpousesInOneGroupShowItEveryFiveSeconds()
        {
            var (spouse, other) = (await World.CreateSessionAsync(), await World.CreateSessionAsync());
            var friend = await World.CreateSessionAsync();
            spouse.Character.SpouseId = other.Character.CharacterId;
            other.Character.SpouseId = spouse.Character.CharacterId;
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var session in new[] { spouse, other, friend })
            {
                session.Character.MapInstance = _map;
                session.Character.JoinGroup(group);
            }

            CollectionAssert.AreEquivalent(new[] { spouse.Character.CharacterId, other.Character.CharacterId }, CoupleEffects());

            World.Clock.Advance(Duration.FromMilliseconds(4999));
            Assert.AreEqual(0, CoupleEffects().Length);

            World.Clock.Advance(Duration.FromMilliseconds(1));
            Assert.AreEqual(2, CoupleEffects().Length);
        }

        [TestMethod]
        public async Task SpousesWhoAreNotGroupedShowNothing()
        {
            var (spouse, other) = (await World.CreateSessionAsync(), await World.CreateSessionAsync());
            spouse.Character.SpouseId = other.Character.CharacterId;
            spouse.Character.MapInstance = _map;
            other.Character.MapInstance = _map;

            Assert.AreEqual(0, CoupleEffects().Length);
        }

        private long[] CoupleEffects() => TakeDue().Where(p => p.Id == AmbientEffectSystem.CoupleEffect).Select(p => p.VisualEntityId).ToArray();

        private List<EffectPacket> TakeDue()
        {
            var due = new List<EffectPacket>();
            _system.TakeDue(_map.EcsWorld, World.Clock.GetCurrentInstant(), due);
            return due;
        }
    }
}
