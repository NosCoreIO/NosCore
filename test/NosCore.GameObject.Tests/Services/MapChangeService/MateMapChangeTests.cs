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
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Data.Enumerations.Map;
using NosCore.Tests.Shared;
using Mate = NosCore.GameObject.Services.MateService.Mate;

namespace NosCore.GameObject.Tests.Services.MapChangeService
{
    [TestClass]
    public class MateMapChangeTests
    {
        private static readonly QueryDescription Mates = new QueryDescription().WithAll<MateStateComponent>();

        private const short CoolingSkill = 790;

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
        [DataRow(0, true)]
        [DataRow(1, false)]
        public async Task AFallenMateGetsUpOnlyInItsOwnersOwnMiniland(int ownerOffset, bool getsUp)
        {
            var minilands = new MinilandRegistry();
            World.Inject<IMinilandRegistry>(minilands);
            World.UseReal<IMateRevivalService, MateRevivalService>();
            minilands.Register(_session.Character.CharacterId + ownerOffset,
                new Miniland { OwnerId = _session.Character.CharacterId + ownerOffset, MapInstanceId = _destination.MapInstanceId });
            _pet.Fall(_start);
            _pet.TryKnockOut(World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(3)), 50);

            await World.Create<GameObject.Services.MapChangeService.MapChangeService>()
                .ChangeMapInstanceAsync(_session, _destination.MapInstanceId, 1, 1);

            Assert.AreEqual(1, _pet.CurrentHp);
            Assert.AreEqual(getsUp ? 1 : null, _pet.Entity?.Drawn().InNonPlayerSubPacket?.InAliveSubPacket?.Hp);
            Assert.AreEqual(getsUp, _pet.Entity != null);
            Assert.AreEqual(getsUp ? MateState.WithOwner : MateState.Recovering, _pet.State);
        }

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
        [DataRow(MapInstanceType.SheepFarmInstance)]
        [DataRow(MapInstanceType.DodgeMeteorInstance)]
        [DataRow(MapInstanceType.BushiKingDefenceInstance)]
        public async Task ATeamMateWaitsOutsideAMiniRaidAndIsBackAfterIt(MapInstanceType raid)
        {
            _destination.MapInstanceType = raid;
            await ChangeMapAsync();
            Assert.AreEqual((0, 0), (MateEntities(_start), MateEntities(_destination)));

            await World.MapChangeService.ChangeMapInstanceAsync(_session, _start.MapInstanceId, 1, 1);

            Assert.AreEqual((1, 0), (MateEntities(_start), MateEntities(_destination)));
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
        [DataRow(MapInstanceType.RaidInstance, true)]
        [DataRow(MapInstanceType.BaseMapInstance, false)]
        public async Task LeavingARaidReadiesTheSkillsOfTheTeam(MapInstanceType left, bool ready)
        {
            var partner = TestMates.Partner(_session.Character.CharacterId);
            _session.Character.Mates[partner.MateTransportId] = partner;
            await partner.SpawnAsync(_session.Character, _start, 3, 3, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var readyAt = World.Clock.GetCurrentInstant() + Duration.FromSeconds(30);
            foreach (var entity in new[] { _pet.Entity.NotNull(), partner.Entity.NotNull() })
            {
                entity.NextUsableAt[CoolingSkill] = readyAt;
                entity.PendingResets[1] = readyAt;
            }

            _start.MapInstanceType = left;
            _session.LastPackets.Clear();

            await ChangeMapAsync();

            Assert.AreEqual(ready ? 1 : 0, _session.LastPackets.OfType<PetsrPacket>().Count(p => p.Slot == -1));
            Assert.AreEqual(ready ? 1 : 0, _session.LastPackets.OfType<PsrPacket>().Count(p => p.Type == 1));
            Assert.AreEqual(!ready, _pet.SkillsReadyAt.ContainsKey(CoolingSkill));
            Assert.AreEqual(!ready, partner.SkillsReadyAt.ContainsKey(CoolingSkill));
        }

        [TestMethod]
        public async Task LeavingARaidReadiesTheSkillsOfAFallenMateToo()
        {
            _pet.SkillsReadyAt[CoolingSkill] = World.Clock.GetCurrentInstant() + Duration.FromSeconds(30);
            _pet.Fall(_start);
            _pet.RevivesAt = World.Clock.GetCurrentInstant() + Duration.FromMinutes(3);
            _start.MapInstanceType = MapInstanceType.RaidInstance;

            await ChangeMapAsync();

            Assert.IsEmpty(_pet.SkillsReadyAt);
        }

        [TestMethod]
        public async Task ATeamMateWindingUpABlowCanStrikeOnTheNewMap()
        {
            var winding = _pet.Entity.NotNull();
            winding.CastingUntil = Instant.MaxValue;

            await ChangeMapAsync();

            Assert.AreEqual(Instant.MinValue, _pet.Entity.NotNull().CastingUntil);
        }

        [TestMethod]
        public async Task ATeamMateForgetsWhatItWasFightingOnTheOldMap()
        {
            _pet.Entity.NotNull().Update(new GameObject.Ecs.ComponentChange<AggroComponent>((ref AggroComponent aggro) =>
                aggro = aggro with { TargetVisualId = 42, WeighsAgainAt = Instant.MaxValue }));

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
        public async Task ATeamIsAnnouncedGoneOnceTheMapIsHeldForTheMove()
        {
            _start.LastPackets.Clear();
            var held = new TaskCompletionSource();
            var letGo = new TaskCompletionSource();
            var busy = Task.Run(() => _start.Executor.RunAsync(async () =>
            {
                held.SetResult();
                await letGo.Task;
            }));
            await held.Task;

            var leaving = Task.Run(ChangeMapAsync);
            await Task.Delay(200);
            var goneEarly = _start.LastPackets.OfType<OutPacket>().Any();
            letGo.SetResult();
            await Task.WhenAll(busy, leaving);

            Assert.IsFalse(goneEarly);
            Assert.IsTrue(_start.LastPackets.OfType<OutPacket>().Any(s => s.VisualId == _pet.MateTransportId));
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
