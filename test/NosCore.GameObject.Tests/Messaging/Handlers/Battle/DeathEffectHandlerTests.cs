//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class DeathEffectHandlerTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        public async Task AMonsterWithADeathEffectPlaysItWhereItDies()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var bomber = map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1023, MaxHp = 100, EffectIdOnDeath = 4896 }, 3, 5, false);

            await World.Create<DeathEffectHandler>().Handle(new EntityDiedEvent(bomber, null));

            PacketAssert.AreEqual(new EffectPacket
            {
                EffectType = VisualType.Monster,
                VisualEntityId = bomber.VisualId,
                Id = 4896,
            }, map.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        public async Task AMonsterWithoutOnePlaysNothing()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var dander = map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 27, MaxHp = 100 }, 3, 5, false);

            await World.Create<DeathEffectHandler>().Handle(new EntityDiedEvent(dander, null));

            Assert.IsFalse(map.LastPackets.OfType<EffectPacket>().Any());
        }
    }
}
