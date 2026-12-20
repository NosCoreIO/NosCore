//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Tests.Shared;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Services.BattleService;
using Microsoft.Extensions.Logging;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class MonsterRespawnHandlerTests
    {
        [TestMethod]
        public async Task PlayerDeathIsIgnored()
        {
            // Player corpses go through the revive flow, not the respawn handler.
            // Passing a non-monster victim should be a no-op (no aggro clear either,
            // since the player doesn't own monster aggro state).
            var aggro = new Mock<IAggroService>();
            var handler = new MonsterRespawnHandler(aggro.Object, new NodaTime.Testing.FakeClock(NodaTime.Instant.FromUtc(2026, 1, 1, 0, 0)));

            var playerVictim = new Mock<IAliveEntity>().Object;
            var killer = new Mock<IAliveEntity>().Object;

            await handler.Handle(new EntityDiedEvent(playerVictim, killer));

            aggro.Verify(a => a.Clear(It.IsAny<IAliveEntity>()), Times.Never);
        }

        [TestMethod]
        public async Task AnNpcKilledOnABaseMapIsGivenItsRespawnTime()
        {
            var world = await TestWorld.CreateAsync();
            var map = world.GetBaseMap(TestWorld.TestMapId);
            map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 1, VNum = 1, MapX = 1, MapY = 1 } },
                new NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, MaxHp = 10, RespawnTime = 50 } }));
            var npc = map.GetNpcById(1).NotNull();
            npc.IsAlive = false;

            await world.Create<MonsterRespawnHandler>().Handle(new EntityDiedEvent(npc, world.SpawnMonster()));

            Assert.AreEqual(world.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(5)), npc.RespawnAt);
        }

        [TestMethod]
        public async Task AnNpcPlacedWhileTheMapRunsStaysDown()
        {
            var world = await TestWorld.CreateAsync();
            var npc = world.SpawnNpc();
            npc.IsAlive = false;

            await world.Create<MonsterRespawnHandler>().Handle(new EntityDiedEvent(npc, world.SpawnMonster()));

            Assert.IsNull(npc.RespawnAt);
        }
    }
}
