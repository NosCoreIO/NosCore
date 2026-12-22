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
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Mates;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Mates
{
    // The rules are tested on PetSkillService and MateControlService; these check what the order asks of them.
    [TestClass]
    public class UpetPacketHandlerTests
    {
        private const short PetSkill = 664;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IPetSkillService> _skills;
        private Mock<IMateControlService> _control;
        private UpetPacketHandler _handler;
        private Mate _pet;
        private MonsterComponentBundle _monster;
        private long _ownerId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _ownerId = _session.Character.CharacterId;
            var map = _session.Character.MapInstance;
            _skills = World.Freeze<Mock<IPetSkillService>>();
            _control = World.Freeze<Mock<IMateControlService>>();
            _handler = World.Create<UpetPacketHandler>();

            _pet = TestMates.Pet(_ownerId);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_session.Character, map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 9100, MapId = 0, MapX = 6, MapY = 5, VNum = 2 } },
                new NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 1 } }));
            _monster = map.EnumerateMonsters().Single(m => m.VisualId == 9100);
        }

        [TestMethod]
        public async Task ASkillOrderOnAMonsterIsCastOnIt()
        {
            await OrderAsync(VisualType.Monster, _monster.VisualId, PetSkill);

            _skills.Verify(s => s.CastAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), _pet.MateTransportId,
                PetSkill, It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == _monster.VisualId)), Times.Once);
            _control.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ASkillOrderNamingThePetIsCastAroundIt()
        {
            await OrderAsync(VisualType.Npc, _pet.MateTransportId, PetSkill);

            _skills.Verify(s => s.CastAsync(It.IsAny<PlayerComponentBundle>(), _pet.MateTransportId, PetSkill,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _pet.MateTransportId)), Times.Once);
        }

        [TestMethod]
        public async Task ASkillOrderOnAPlayerIsCastOnThem()
        {
            var ownerId = _session.Character.VisualId;
            await OrderAsync(VisualType.Player, ownerId, PetSkill);

            _skills.Verify(s => s.CastAsync(It.IsAny<PlayerComponentBundle>(), _pet.MateTransportId, PetSkill,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Player && e.VisualId == ownerId)), Times.Once);
            _control.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task AnOrderWithoutASkillIsABasicAttack()
        {
            await OrderAsync(VisualType.Monster, _monster.VisualId, 0);

            _control.Verify(s => s.AttackAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), _pet.MateTransportId,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == _monster.VisualId)), Times.Once);
            _skills.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ABasicAttackCanAimAtAPlayer()
        {
            var other = await World.CreateSessionAsync();
            var otherId = other.Character.VisualId;

            await OrderAsync(VisualType.Player, otherId, 0);

            _control.Verify(s => s.AttackAsync(It.IsAny<PlayerComponentBundle>(), _pet.MateTransportId,
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Player && e.VisualId == otherId)), Times.Once);
        }

        [TestMethod]
        public async Task ABasicAttackOnAnUnknownTargetIsIgnored()
        {
            await OrderAsync(VisualType.Monster, 4242, 0);

            _control.VerifyNoOtherCalls();
        }

        private Task OrderAsync(VisualType targetType, long targetId, short skillVNum) => _handler.ExecuteAsync(new UpetPacket
        {
            MateTransportId = _pet.MateTransportId,
            TargetType = targetType,
            TargetId = targetId,
            SkillVNum = skillVNum
        }, _session);
    }
}
