//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillReachTests
    {
        [TestMethod]
        [DataRow(1, 1, true)]
        [DataRow(1, 3, true)]
        [DataRow(1, 4, false)]
        [DataRow(7, 9, true)]
        [DataRow(7, 10, false)]
        public void ATargetedSkillReachesItsRangePlusTheTwoCellsATargetMayHaveWalked(int range, int distance, bool inReach)
        {
            Assert.AreEqual(inReach, SkillReach.IsInReach(targetType: 0, (byte)range, targetRange: 0, distance));
        }

        [TestMethod]
        [DataRow(4, 7, 13, true)]
        [DataRow(4, 7, 14, false)]
        [DataRow(-2, 3, 3, true)]
        [DataRow(-2, 3, 4, false)]
        [DataRow(-5, 3, 3, true)]
        [DataRow(-5, 3, 4, false)]
        public void ARangeBonusMovesTheEdgeOfATargetedSkillButNeverBelowTheNextCell(int bonus, int range, int distance, bool inReach)
        {
            Assert.AreEqual(inReach, SkillReach.IsInReach(targetType: 0, (byte)range, targetRange: 0, distance, rangeBonus: bonus));
        }

        [TestMethod]
        public void ARangeBonusLeavesACasterCentredSkillAlone()
        {
            Assert.IsFalse(SkillReach.IsInReach(targetType: 1, range: 2, targetRange: 3, distance: 5, rangeBonus: 4));
        }

        [TestMethod]
        [DataRow(3, 6, true)]
        [DataRow(3, 7, false)]
        public void AMonstersAreaWidensTheReach(int area, int distance, bool inReach)
        {
            Assert.AreEqual(inReach, SkillReach.IsInReach(targetType: 0, range: 1, targetRange: 0, distance, (byte)area));
        }

        [TestMethod]
        [DataRow(3, true)]
        [DataRow(4, false)]
        [DataRow(50, false)]
        public void ARangeOfZeroIsMeleeReach(int distance, bool inReach)
        {
            Assert.AreEqual(inReach, SkillReach.IsInReach(targetType: 0, range: 0, targetRange: 0, distance));
        }

        [TestMethod]
        [DataRow(4, true)]
        [DataRow(5, false)]
        [DataRow(50, false)]
        public void ACasterCentredSkillReachesItsAreaPlusOneCell(int distance, bool inReach)
        {
            Assert.AreEqual(inReach, SkillReach.IsInReach(targetType: 1, range: 2, targetRange: 3, distance));
        }

        [TestMethod]
        [DataRow(0, 10, true)]
        [DataRow(5, 10, true)]
        [DataRow(6, 10, true)]
        [DataRow(7, 10, false)]
        [DataRow(1, 1, true)]
        [DataRow(2, 1, false)]
        [DataRow(2, 2, true)]
        [DataRow(3, 2, false)]
        public void AStepIsHalfTheSpeedPlusTheCellLeftBehind(int distance, int speed, bool withinOneStep)
        {
            Assert.AreEqual(withinOneStep, SkillReach.IsWithinOneStep(distance, (byte)speed));
        }
    }
}
