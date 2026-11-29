//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Tests.Shared;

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
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5);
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
        public async Task AnEmptyLineIsNotSaidByTheMate()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5);

            Assert.IsFalse(await _service.TalkAsync(_session.Character, pet.MateTransportId, " "));
        }
    }
}
