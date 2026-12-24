//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Tests.Services.MapInstanceGenerationService
{
    [TestClass]
    public class MapDoorTests
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
        private readonly MapDoor _door = new();

        [TestMethod]
        public void TheDoorStaysOpenWhileSomebodyComesIn()
        {
            using (_door.TryHold())
            {
                Assert.IsFalse(_door.TryClose(() => true));
            }

            Assert.IsTrue(_door.TryClose(() => true));
        }

        [TestMethod]
        public void OnlyOneCallerClosesTheDoor()
        {
            Assert.IsFalse(_door.TryClose(() => false), "somebody is inside");
            Assert.IsTrue(_door.TryClose(() => true));
            Assert.IsFalse(_door.TryClose(() => true));
        }

        [TestMethod]
        public void NobodyComesThroughAClosedDoor()
        {
            _door.TryClose(() => true);

            Assert.IsNull(_door.TryHold());
        }

        [TestMethod]
        public async Task ClosingWaitsForThoseOnTheWayInAndTurnsAwayTheRest()
        {
            var arriving = _door.TryHold();

            var closing = _door.CloseAsync(Patience, TimeProvider.System);

            Assert.IsNull(_door.TryHold());
            Assert.IsFalse(closing.IsCompleted);
            arriving?.Dispose();
            await closing.WaitAsync(Patience);
        }

        [TestMethod]
        public async Task ClosingGivesUpOnAnArrivalThatNeverEnds()
        {
            using var stuck = _door.TryHold();

            await _door.CloseAsync(TimeSpan.FromMilliseconds(20), TimeProvider.System).WaitAsync(Patience);

            Assert.IsNull(_door.TryHold());
        }
    }
}
