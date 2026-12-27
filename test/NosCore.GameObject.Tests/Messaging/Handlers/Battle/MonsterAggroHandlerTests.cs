//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class MonsterAggroHandlerTests
    {
        [TestMethod]
        public async Task DamageOnAMonsterIsWeighed()
        {
            var targets = new Mock<IMonsterTargetResolver>();
            var handler = new MonsterAggroHandler(targets.Object);

            var monster = new Mock<INonPlayableEntity>();
            var player = new Mock<IAliveEntity>().Object;

            await handler.Handle(new EntityDamagedEvent(player, monster.Object, 42, false, 1, 43));

            targets.Verify(a => a.StruckBy(monster.Object, player), Times.Once);
        }

        [TestMethod]
        public async Task DamageOnPlayerDoesNothing()
        {
            var targets = new Mock<IMonsterTargetResolver>();
            var handler = new MonsterAggroHandler(targets.Object);

            var attacker = new Mock<IAliveEntity>().Object;
            var victim = new Mock<IAliveEntity>().Object;

            await handler.Handle(new EntityDamagedEvent(attacker, victim, 10, false, 1, 11));

            targets.Verify(a => a.StruckBy(It.IsAny<INonPlayableEntity>(), It.IsAny<IAliveEntity>()), Times.Never);
        }

        [TestMethod]
        public async Task ABlowWithoutDamageDoesNothing()
        {
            var targets = new Mock<IMonsterTargetResolver>();

            await new MonsterAggroHandler(targets.Object).Handle(new EntityDamagedEvent(
                new Mock<IAliveEntity>().Object, new Mock<INonPlayableEntity>().Object, 0, false, 43, 43));

            targets.VerifyNoOtherCalls();
        }
    }
}
