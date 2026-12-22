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
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class NpcDeathHandlerTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        public async Task AKilledNpcIsShownDeadAsItsOwnKiller()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var guard = World.SpawnNpc();

            await World.Create<NpcDeathHandler>().Handle(new EntityDiedEvent(guard, World.SpawnMonster()));

            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Npc,
                VisualId = guard.VisualId,
                TargetVisualType = VisualType.Npc,
                TargetId = guard.VisualId,
            }, map.LastPackets.OfType<DiePacket>().Single());
        }

        [TestMethod]
        public async Task AKilledMonsterGetsNoDieLine()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            var dander = map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 27, MaxHp = 100 }, 3, 5, false);

            await World.Create<NpcDeathHandler>().Handle(new EntityDiedEvent(dander, null));

            Assert.IsFalse(map.LastPackets.OfType<DiePacket>().Any());
        }
    }
}
