//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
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
            (_session.Character.MapX, _session.Character.MapY) = (1, 1);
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
        public async Task APushDuringAMapChangeKeepsTheCellOfArrival()
        {
            await new Spec("A push that lands while the player is changing maps leaves the cell they arrive on alone")
                .Given(ThePlayerIsChangingMaps)
                .WhenAsync(ThePlayerIsSlidTo_, (short)5, (short)6)
                .Then(TheWayHomeShouldLeadTo_, (short)1, (short)1)
                .ExecuteAsync();
        }

        private void ThePlayerIsChangingMaps() => _session.Character.IsChangingMapInstance = true;

        private void ThePlayerIsInATimeSpace() => _session.Character.MapInstance = World.CreateTimeSpaceRoom();

        private Task ThePlayerIsSlidTo_(short x, short y) => _session.Character.ForceMoveAsync(x, y, 10);

        private void TheWayHomeShouldLeadTo_(short x, short y) =>
            Assert.AreEqual((x, y), (_session.Character.MapX, _session.Character.MapY));
    }
}
