//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.ScriptedInstanceService;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceClearPointsTests
    {
        // Traced clears (official EU traces, 2026-11-15 to 2026-11-29): time-space, running score at the end
        // (the last rnsc), Perfect stamps, whole percent of the clock left, level penalty, Mission Clear points.
        [TestMethod]
        [DataRow(404, 820, "111", 52, 50, 827)]
        [DataRow(405, 443, "111", 30, 50, 451)]
        [DataRow(406, 554, "111", 31, 50, 548)]
        [DataRow(407, 327, "111", 59, 50, 425)]
        [DataRow(68, 1081, "110", 27, 40, 989)]
        [DataRow(33, 1357, "111", 79, 66, 919)]
        [DataRow(23, 681, "001", 82, 86, 182)]
        [DataRow(13, 200, "101", 69, 0, 665)]
        [DataRow(9, 839, "010", 18, 4, 972)]
        [DataRow(0, 300, "011", 72, 10, 702)]
        [DataRow(5, 255, "111", 39, 0, 627)]
        [DataRow(16, 50, "000", 75, 0, 425)]
        [DataRow(3, 194, "000", 82, 18, 496)]
        public void ATracedClearScoresItsTracedPoints(int timeSpace, int runningScore, string perfect,
            int percentOfClockLeft, int penalty, int points)
        {
            var stamps = perfect.Select(c => c == '1').ToList();

            var total = TimeSpaceClearPoints.Total(runningScore, stamps, percentOfClockLeft);

            Assert.AreEqual(points, TimeSpaceClearPoints.AfterPenalty(total, penalty), $"time-space {timeSpace}");
        }

        [TestMethod]
        public void EachStampTakesItsShareOfTheRunningScoreRoundedDownOnItsOwn()
        {
            // 30% + 10% + 30% of 147, rounded down one by one: 44 + 14 + 44, where 70% of 147 is 102.
            Assert.AreEqual(147 + 44 + 14 + 44, TimeSpaceClearPoints.Total(147, [true, true, true], 0));
        }

        [TestMethod]
        public void ThePenaltyTakesItsShareRoundedDown()
        {
            // 50% of 1 655 takes 827, leaving 828.
            Assert.AreEqual(828, TimeSpaceClearPoints.AfterPenalty(1655, 50));
        }

        [TestMethod]
        public void AFullPenaltyLeavesNothing()
        {
            Assert.AreEqual(0, TimeSpaceClearPoints.AfterPenalty(1655, 100));
        }
    }
}
