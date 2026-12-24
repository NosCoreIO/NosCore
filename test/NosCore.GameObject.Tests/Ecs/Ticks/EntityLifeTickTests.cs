//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class EntityLifeTickTests
    {
        private TestWorld World;
        private MapInstance Map;
        private Mock<IMonsterAi> Ai;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Map = await World.CreateIdleMapAsync(0);
            Ai = World.Freeze<Mock<IMonsterAi>>();
            Ai.Setup(a => a.TickAsync(It.IsAny<INonPlayableEntity>())).ReturnsAsync(true);
            World.SpawnMonster(map: Map);
        }

        [TestMethod]
        [DataRow(false, 1)]
        [DataRow(true, 0)]
        public async Task MonstersActUnlessTheirMapStandsStill(bool standStill, int turns)
        {
            Map.MonstersStandStill = standStill;

            await World.Create<EntityLifeTick>().TickAsync(Map, World.Clock.GetCurrentInstant());

            Ai.Verify(a => a.TickAsync(It.IsAny<INonPlayableEntity>()), Times.Exactly(turns));
        }

        [TestMethod]
        public async Task NobodyActsWhileATalkStopsTheRoom()
        {
            Map.OnlyPlayersAct = true;

            await World.Create<EntityLifeTick>().TickAsync(Map, World.Clock.GetCurrentInstant());

            Ai.Verify(a => a.TickAsync(It.IsAny<INonPlayableEntity>()), Times.Never);
        }
    }
}
