//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;
using Mate = NosCore.GameObject.Services.MateService.Mate;

namespace NosCore.GameObject.Tests.Services.MapChangeService
{
    [TestClass]
    public class MateMapChangeTests
    {
        private static readonly QueryDescription Mates = new QueryDescription().WithAll<MateStateComponent>();

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _start;
        private MapInstance _destination;
        private Mate _pet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _start = _session.Character.MapInstance;
            _destination = World.GetBaseMap(1);
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_session.Character, _start, 2, 2, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private Task ChangeMapAsync() =>
            World.MapChangeService.ChangeMapInstanceAsync(_session, _destination.MapInstanceId, 1, 1);

        private static int MateEntities(MapInstance map) => map.EcsWorld.Exclusive(w => w.CountEntities(in Mates));

        [TestMethod]
        public async Task ATeamMateFollowsItsOwnerToTheNewMap()
        {
            var bundle = _pet.Entity.NotNull();

            await ChangeMapAsync();

            Assert.AreEqual(_destination.EcsWorld, bundle.World);
            Assert.AreEqual(_destination, bundle.MapInstance);
            Assert.AreEqual((0, 1), (MateEntities(_start), MateEntities(_destination)));
        }

        [TestMethod]
        public async Task ATeamMateKeepsItsBuffsAndHealthAcrossTheMove()
        {
            var bundle = _pet.Entity.NotNull();
            bundle.Hp = 40;
            bundle.BuffState().NotNull()[153] = new BuffInstance(153, BuffType.Good, null,
                Instant.MinValue, Instant.MaxValue, Array.Empty<BCardDto>());

            await ChangeMapAsync();

            var moved = _pet.Entity.NotNull();
            Assert.AreEqual(40, moved.Hp);
            Assert.IsTrue(moved.BuffState().NotNull().ContainsKey(153));
        }

        [TestMethod]
        public async Task ATeamMateForgetsWhatItWasFightingOnTheOldMap()
        {
            _pet.Entity.NotNull().Update(new GameObject.Ecs.ComponentChange<AggroComponent>((ref AggroComponent aggro) =>
                aggro = aggro with { TargetVisualId = 42, ThreatScore = 9 }));

            await ChangeMapAsync();

            Assert.AreEqual(AggroComponent.Fresh, (AggroComponent)_pet.Entity.NotNull());
        }

        [TestMethod]
        public async Task ATeamMateIsShownOnTheNewMapAndRemovedFromTheOldOne()
        {
            _start.LastPackets.Clear();
            _destination.LastPackets.Clear();

            await ChangeMapAsync();

            Assert.IsTrue(_start.LastPackets.OfType<OutPacket>().Any(s => s.VisualId == _pet.MateTransportId));
            Assert.IsTrue(_destination.LastPackets.OfType<InPacket>().Any(s => s.VisualId == _pet.MateTransportId));
        }

        [TestMethod]
        public async Task AMateOutsideTheTeamStaysBehind()
        {
            _pet.IsTeamMember = false;
            _pet.Entity.NotNull().Hp = 40;

            await ChangeMapAsync();

            Assert.IsNull(_pet.Entity);
            Assert.AreEqual(40, _pet.Hp);
            Assert.AreEqual((0, 0), (MateEntities(_start), MateEntities(_destination)));
        }
    }
}
