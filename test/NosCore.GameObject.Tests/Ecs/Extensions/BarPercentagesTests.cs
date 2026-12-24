//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class BarPercentagesTests
    {
        [TestMethod]
        [DataRow(250, 1000, 25, 25, 25)]
        [DataRow(641, 680, 94, 100, 106)]
        [DataRow(5, 1000, 1, 1, 1)]
        [DataRow(0, 1000, 1, 1, 1)]
        [DataRow(50, 50, 100, 0, 1)]
        [DataRow(30_000_000, 40_000_000, 75, 75, 75)]
        public void EveryLineRoundsItsOwnWayDown(int hp, int maxHp, int inThePartyPanel, int asTheTarget, int whenStruck)
        {
            Assert.AreEqual(inThePartyPanel, BarPercentages.PartyHp(hp, maxHp));
            Assert.AreEqual(asTheTarget, BarPercentages.SelectedHp(hp, maxHp));
            Assert.AreEqual(whenStruck, BarPercentages.StruckHp(hp, maxHp, isAlive: true));
        }

        [TestMethod]
        public void ABlowThatKillsLeavesNothing() => Assert.AreEqual(0, BarPercentages.StruckHp(0, 1000, isAlive: false));

        [TestMethod]
        public void MpMayShowAsEmpty()
        {
            Assert.AreEqual(0, BarPercentages.Mp(9, 1000));
            Assert.AreEqual(99, BarPercentages.Mp(999, 1000));
        }
    }
}
