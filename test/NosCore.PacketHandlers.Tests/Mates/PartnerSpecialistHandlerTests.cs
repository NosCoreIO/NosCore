//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Mates;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Mates
{
    // The rules are tested on PartnerSpecialistService (PartnerSpecialistTransformTests,
    // PartnerSpecialistLearningTests, PartnerSpecialistCastTests); these check what each packet asks of it.
    [TestClass]
    public class PartnerSpecialistHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IPartnerSpecialistService> _specialists;
        private Mate _partner;
        private MonsterComponentBundle _monster;
        private long _ownerId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _ownerId = _session.Character.CharacterId;
            var map = _session.Character.MapInstance;
            _specialists = World.Freeze<Mock<IPartnerSpecialistService>>();

            _partner = TestMates.Partner(_ownerId);
            _session.Character.Mates[_partner.MateTransportId] = _partner;
            await _partner.SpawnAsync(_session.Character, map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 9100, MapId = 0, MapX = 6, MapY = 5, VNum = 2 } },
                new NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 1 } }));
            _monster = map.EnumerateMonsters().Single(m => m.VisualId == 9100);
        }

        [TestMethod]
        public async Task CallingUpTheSpecialistTogglesIt()
        {
            await World.Create<PslPacketHandler>().ExecuteAsync(new PslPacket { Type = PslPacketType.Unwear }, _session);

            _specialists.Verify(s => s.ToggleAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId)), Times.Once);
            _specialists.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheEndOfTheBarTransformsThePartner()
        {
            await World.Create<PslPacketHandler>().ExecuteAsync(new PslPacket { Type = PslPacketType.Wear }, _session);

            _specialists.Verify(s => s.TransformAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId)), Times.Once);
            _specialists.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ASkillIsLearnedOnThePartnerAndSlotTheClickNames()
        {
            await World.Create<PsopPacketHandler>().ExecuteAsync(new PsopPacket { PetSlot = 2, SkillSlot = 1 }, _session);

            _specialists.Verify(s => s.LearnSkillAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 2, 1, false),
                Times.Once);
        }

        [TestMethod]
        public async Task ASkillOrderOnAMonsterIsCastOnIt()
        {
            await CastAsync(VisualType.Monster, _monster.VisualId);

            _specialists.Verify(s => s.CastAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId),
                _partner.MateTransportId, 2,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == _monster.VisualId)), Times.Once);
        }

        [TestMethod]
        public async Task ASkillOrderNamingThePartnerIsCastAroundIt()
        {
            await CastAsync(VisualType.Npc, _partner.MateTransportId);

            _specialists.Verify(s => s.CastAsync(It.IsAny<PlayerComponentBundle>(), _partner.MateTransportId, 2,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _partner.MateTransportId)), Times.Once);
        }

        [TestMethod]
        public async Task ASkillOrderOnAnotherNpcIsIgnored()
        {
            await CastAsync(VisualType.Npc, 999999);

            _specialists.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ASkillOrderOnAPlayerIsCastOnThem()
        {
            var ownerId = _session.Character.VisualId;
            await CastAsync(VisualType.Player, ownerId);

            _specialists.Verify(s => s.CastAsync(It.IsAny<PlayerComponentBundle>(), _partner.MateTransportId, 2,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Player && e.VisualId == ownerId)), Times.Once);
        }

        [TestMethod]
        public async Task ASkillOrderOnAnotherPlayersPartnerIsCastOnIt()
        {
            var other = await World.CreateSessionAsync();
            var theirs = TestMates.Partner(other.Character.CharacterId);
            other.Character.Mates[theirs.MateTransportId] = theirs;
            await theirs.SpawnAsync(other.Character, other.Character.MapInstance, 7, 5,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            var theirId = theirs.MateTransportId;
            await CastAsync(VisualType.Npc, theirId);

            _specialists.Verify(s => s.CastAsync(It.IsAny<PlayerComponentBundle>(), _partner.MateTransportId, 2,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == theirId)), Times.Once);
        }

        private Task CastAsync(VisualType targetType, long targetId) => World.Create<UpsPacketHandler>().ExecuteAsync(new UpsPacket
        {
            MateTransportId = _partner.MateTransportId,
            TargetType = targetType,
            TargetId = targetId,
            SkillSlot = 2
        }, _session);
    }
}
