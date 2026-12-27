//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class PlaceOfRevivalTests
    {
        private const short Village = TestWorld.ShopMapId;
        private const byte Obstacle = 1;
        private const byte Side = 10;

        private PlayerComponentBundle _character;
        private RespawnService _service;
        private GameObject.Map.Map _village;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _character = (await world.CreateSessionAsync()).Character;
            _village = world.GetBaseMap(Village).Map;
            _character.Respawns.Clear();
            _character.Respawns.Add(new RespawnDto
            {
                CharacterId = _character.CharacterId, MapId = Village, X = 5, Y = 5, RespawnMapTypeId = RespawnType.DefaultAct1
            });
            _service = world.UseReal<IRandomProvider, RandomProvider>().Create<RespawnService>();
        }

        [TestMethod]
        public void NobodyWakesUpInsideAWall()
        {
            _village.Data = Ground(blocked: (x, y) => y < 5);

            Assert.IsTrue(WakeUps().All(cell => _village.IsWalkable(cell.X, cell.Y)));
        }

        [TestMethod]
        public void TheFallenWakeUpAroundThePlaceOfRevival()
        {
            _village.Data = Ground(blocked: (_, _) => false);

            var cells = WakeUps().Distinct().ToList();

            Assert.IsTrue(cells.Count > 1);
            Assert.IsTrue(cells.All(cell => cell.X is >= 0 and <= 10 && cell.Y is >= 0 and <= 10));
        }

        [TestMethod]
        public void APlaceWithNoOpenGroundAroundItIsKeptAsItIs()
        {
            _village.Data = Ground(blocked: (_, _) => true);

            Assert.IsTrue(WakeUps().All(cell => cell is (5, 5)));
        }

        private List<(short X, short Y)> WakeUps() => Enumerable.Range(0, 100)
            .Select(_ => _service.GetRespawnLocation(_character, RespawnType.DefaultAct1))
            .Select(place => (place.X, place.Y))
            .ToList();

        private static byte[] Ground(System.Func<int, int, bool> blocked) =>
        [
            Side, 0, Side, 0,
            .. Enumerable.Range(0, Side * Side).Select(i => blocked(i % Side, i / Side) ? Obstacle : (byte)0)
        ];
    }
}
