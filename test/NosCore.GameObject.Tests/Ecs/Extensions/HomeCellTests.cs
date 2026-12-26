//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class HomeCellTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            (_session.Character.PositionX, _session.Character.PositionY) = (1, 1);
        }

        [TestMethod]
        public async Task AChargeOnTheOpenWorldMovesTheCellAnInstanceSendsBackTo()
        {
            await new Spec("A player slid along the open world comes out of an instance where the slide left them")
                .WhenAsync(ThePlayerIsSlidTo_, (short)5, (short)6)
                .Then(TheWayHomeShouldLeadTo_, (short)5, (short)6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChargeInsideAnInstanceKeepsTheCellItWasEnteredFrom()
        {
            await new Spec("A slide inside an instance leaves the way home alone")
                .Given(ThePlayerIsInATimeSpace)
                .WhenAsync(ThePlayerIsSlidTo_, (short)5, (short)6)
                .Then(TheWayHomeShouldLeadTo_, (short)1, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringAnInstanceKeepsTheCellOfTheLastSlide()
        {
            await new Spec("A player slid along the open world and then taken into an instance comes back to where the slide left them")
                .GivenAsync(ThePlayerIsSlidTo_, (short)5, (short)6)
                .When(ThePlayerIsInATimeSpace)
                .Then(TheWayHomeShouldLeadTo_, (short)5, (short)6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportRightOnArrivalMovesTheWayHome()
        {
            await new Spec("A party teleport that reaches a player still arriving on an open-world map moves their way home too")
                .Given(ThePlayerIsChangingMaps)
                .WhenAsync(ThePlayerIsTeleportedTo_, (short)5, (short)6)
                .Then(TheWayHomeShouldLeadTo_, (short)5, (short)6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APositionWrittenDirectlyMovesTheWayHome()
        {
            await new Spec("However a player's position is written on the open world, it is their way home")
                .When(ThePositionIsWritten__, (short)7, (short)8)
                .Then(TheWayHomeShouldLeadTo_, (short)7, (short)8)
                .ExecuteAsync();
        }

        private void ThePlayerIsChangingMaps() => _session.Character.IsChangingMapInstance = true;

        private void ThePlayerIsInATimeSpace() => Assert.IsTrue(MapChangeService.MovePlayer(
            _session, _session.Character.MapInstance, World.CreateTimeSpaceRoom(), 2, 2));

        private Task ThePlayerIsTeleportedTo_(short x, short y) => _session.Character.TeleportAsync(x, y);

        private void ThePositionIsWritten__(short x, short y) =>
            (_session.Character.PositionX, _session.Character.PositionY) = (x, y);

        private Task ThePlayerIsSlidTo_(short x, short y) => _session.Character.ForceMoveAsync(x, y, 10);

        private void TheWayHomeShouldLeadTo_(short x, short y) =>
            Assert.AreEqual((x, y), (_session.Character.MapX, _session.Character.MapY));
    }
}
