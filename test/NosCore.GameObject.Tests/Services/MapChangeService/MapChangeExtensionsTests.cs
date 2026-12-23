//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MapChangeService
{
    [TestClass]
    public class MapChangeExtensionsTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChange;
        private bool? _wasAliveOnTheWay;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = new Mock<IMapChangeService>();
            _mapChange.Setup(m => m.ChangeMapAsync(_session, 1, 50, 60))
                .Callback(() => _wasAliveOnTheWay = _session.Character.IsAlive).Returns(Task.CompletedTask);
        }

        [TestMethod]
        public async Task AFallenPlayerStandsUpOnlyOnceTheyHaveLeft()
        {
            await new Spec("A fallen player taken away stands up on arrival, with one HP and one MP")
                .Given(ThePlayerHasHp_, 0)
                .WhenAsync(TheyAreBroughtBack)
                .Then(TheyShouldHaveTravelledAlive_, false)
                .And(TheyShouldBeAliveWithHp_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStandingPlayerKeepsTheirHp()
        {
            await new Spec("A player still standing is taken away as they are")
                .Given(ThePlayerHasHp_, 30)
                .WhenAsync(TheyAreBroughtBack)
                .Then(TheyShouldHaveTravelledAlive_, true)
                .And(TheyShouldBeAliveWithHp_, 30)
                .ExecuteAsync();
        }

        private void ThePlayerHasHp_(int hp)
        {
            _session.Character.Hp = hp;
            _session.Character.IsAlive = hp > 0;
        }

        private Task TheyAreBroughtBack() => _mapChange.Object.BringBackAsync(_session, 1, 50, 60);

        private void TheyShouldHaveTravelledAlive_(bool alive) => Assert.AreEqual(alive, _wasAliveOnTheWay);

        private void TheyShouldBeAliveWithHp_(int hp)
        {
            Assert.IsTrue(_session.Character.IsAlive);
            Assert.AreEqual(hp, _session.Character.Hp);
        }
    }
}
