//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.DigestionService;

namespace NosCore.GameObject.Tests.Services.DigestionService
{
    [TestClass]
    public class DigestionPoolTests
    {
        private readonly DigestionPool _pool = new();

        [TestMethod]
        public void OneSnackHealsFiveEqualTicksThenNothing()
        {
            _pool.Add(250, 250);

            CollectionAssert.AreEqual(new[] { 50, 50, 50, 50, 50 }, HpTicks());
            Assert.AreEqual((0, 0), _pool.Tick());
        }

        [TestMethod]
        public void ASecondSnackSpreadsWhatIsLeftOverFiveNewTicks()
        {
            _pool.Add(1000, 0);
            _pool.Tick();
            _pool.Tick();

            _pool.Add(400, 0);

            CollectionAssert.AreEqual(new[] { 200, 200, 200, 200, 200 }, HpTicks());
        }

        [TestMethod]
        public void ATotalFiveDoesNotDividePaysASixthFullTick()
        {
            _pool.Add(503, 0);

            CollectionAssert.AreEqual(new[] { 100, 100, 100, 100, 100, 100 }, HpTicks());
        }

        [TestMethod]
        public void AShareBelowFiveIsStillPaidWhenAnotherSnackComes()
        {
            _pool.Add(12, 0);
            for (var i = 0; i < 4; i++)
            {
                _pool.Tick();
            }

            _pool.Add(0, 500);

            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 0 }, HpTicks());
        }

        [TestMethod]
        public void HpAndMpAreSpreadOnTheirOwn()
        {
            _pool.Add(1000, 503);

            for (var i = 0; i < 5; i++)
            {
                Assert.AreEqual((200, 100), _pool.Tick());
            }

            Assert.AreEqual((0, 100), _pool.Tick());
            Assert.IsTrue(_pool.IsEmpty);
        }

        private List<int> HpTicks()
        {
            var ticks = new List<int>();
            while (!_pool.IsEmpty)
            {
                ticks.Add(_pool.Tick().Hp);
            }

            return ticks;
        }
    }
}
