//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateControlServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IMateAttackService> _attacks;
        private MateControlService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _attacks = World.Freeze<Mock<IMateAttackService>>();
            _attacks.Setup(s => s.BasicAttackAsync(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity>())).ReturnsAsync(true);
            _service = World.Create<MateControlService>();
        }

        [TestMethod]
        public async Task AMateIsNotSentAtATargetOnAnotherMap()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var elsewhere = World.GetBaseMap(TestWorld.ShopMapId)
                .SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, 5, 5, true);

            Assert.IsFalse(await _service.AttackAsync(_session.Character, pet.MateTransportId, elsewhere));
            _attacks.Verify(s => s.BasicAttackAsync(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity>()), Times.Never);
        }

        [TestMethod]
        public async Task AnIdThatCannotBeAnNpcIsNotSentToAttack()
        {
            var monster = _session.Character.MapInstance
                .SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, 5, 5, true);

            Assert.IsFalse(await _service.AttackAsync(_session.Character, (long)int.MaxValue + 1, monster));
            _attacks.Verify(s => s.BasicAttackAsync(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity>()), Times.Never);
        }

        [TestMethod]
        public async Task AnOwnPetIsSentAtTheTarget()
        {
            var pet = await AnOwnPetOutAsync();
            var monster = AMonster();

            Assert.IsTrue(await _service.AttackAsync(_session.Character, pet.MateTransportId, monster));
            _attacks.Verify(s => s.BasicAttackAsync(It.Is<INonPlayableEntity>(e => e.VisualId == pet.MateTransportId), monster), Times.Once);
            PacketAssert.AreEqual(pet.Entity.NotNull().GenerateEff(5005), _session.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        public async Task AnotherPlayersPetIsNotSentToAttack()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = _session.Character.MapInstance;
            var pet = TestMates.Pet(other.Character.CharacterId);
            other.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(other.Character, other.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            Assert.IsFalse(await _service.AttackAsync(_session.Character, pet.MateTransportId, AMonster()));
            NothingShouldBeSentToAttack();
        }

        [TestMethod]
        public async Task AMateKeptInTheMinilandIsNotSentToAttack()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId, isTeamMember: false);
            _session.Character.Mates[pet.MateTransportId] = pet;

            Assert.IsFalse(await _service.AttackAsync(_session.Character, pet.MateTransportId, AMonster()));
            NothingShouldBeSentToAttack();
        }

        [TestMethod]
        public async Task AnEscortIsSentAtTheTargetItsLeaderPoints()
        {
            var escort = AnEscortLedBy(_session.Character.CharacterId);
            var monster = AMonster();

            Assert.IsTrue(await _service.AttackAsync(_session.Character, escort.VisualId, monster));
            _attacks.Verify(s => s.BasicAttackAsync(It.Is<INonPlayableEntity>(e => e.VisualId == escort.VisualId), monster), Times.Once);
        }

        [TestMethod]
        public async Task AnEscortLedByAnotherPlayerIsNotSentToAttack()
        {
            var escort = AnEscortLedBy(_session.Character.CharacterId + 1);

            Assert.IsFalse(await _service.AttackAsync(_session.Character, escort.VisualId, AMonster()));
            NothingShouldBeSentToAttack();
        }

        private async Task<Mate> AnOwnPetOutAsync()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            return pet;
        }

        private IAliveEntity AMonster() =>
            _session.Character.MapInstance.SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, 6, 5, true);

        private NpcComponentBundle AnEscortLedBy(long leaderId)
        {
            var escort = _session.Character.MapInstance.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 318, MaxHp = 10, Speed = 10 }, 5, 5);
            escort.IsEscort = true;
            escort.LeaderId = leaderId;
            return escort;
        }

        private void NothingShouldBeSentToAttack() =>
            _attacks.Verify(s => s.BasicAttackAsync(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity>()), Times.Never);

        [TestMethod]
        public async Task AnEmptyLineIsNotSaidByTheMate()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            Assert.IsFalse(await _service.TalkAsync(_session.Character, pet.MateTransportId, " "));
        }
    }
}
