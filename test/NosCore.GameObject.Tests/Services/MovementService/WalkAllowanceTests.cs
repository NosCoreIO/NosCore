//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.MovementService;

namespace NosCore.GameObject.Tests.Services.MovementService
{
    [TestClass]
    public class WalkAllowanceTests
    {
        // Walks a long way in the longest stretches a packet may carry, each packet arriving after
        // the stretch before it took to walk, scaled by how early the client is.
        private static bool LongWalkIsAccepted(byte speed, double earliness, bool playersCompete = false)
        {
            var stretch = speed / 2 + 1;
            var owed = 0D;
            var elapsed = 0D;
            for (var packet = 0; packet < 200; packet++)
            {
                var cost = WalkAllowance.Cost(stretch, speed);
                owed = WalkAllowance.OwedAfter(owed, elapsed, cost);
                if (!WalkAllowance.IsAffordable(owed, cost, speed, playersCompete))
                {
                    return false;
                }

                elapsed = cost * earliness;
            }

            return true;
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(11)]
        [DataRow(14)]
        [DataRow(20)]
        [DataRow(28)]
        [DataRow(40)]
        [DataRow(60)]
        public void WalkingAtThePaceOfAnySpeedIsAccepted(int speed)
        {
            Assert.IsTrue(LongWalkIsAccepted((byte)speed, 1));
            Assert.IsTrue(LongWalkIsAccepted((byte)speed, 0.8));
        }

        [TestMethod]
        [DataRow(11)]
        [DataRow(20)]
        [DataRow(40)]
        public void WalkingAtTwiceThePaceIsRefused(int speed)
        {
            Assert.IsFalse(LongWalkIsAccepted((byte)speed, 0.5));
            Assert.IsFalse(LongWalkIsAccepted((byte)speed, 0.5, playersCompete: true));
        }

        [TestMethod]
        public void ACharacterWithNoSpeedCannotStep()
        {
            var cost = WalkAllowance.Cost(1, 0);
            Assert.IsFalse(WalkAllowance.IsAffordable(WalkAllowance.OwedAfter(0, 10_000, cost), cost, 0, false));
        }

        [TestMethod]
        [DataRow(11, 4500, false, true)]
        [DataRow(40, 4500, false, true)]
        [DataRow(11, 9000, false, false)]
        [DataRow(11, 4500, true, false)]
        [DataRow(11, 400, true, true)]
        public void WhatAHungConnectionHeldBackIsWalkedAtOnceWherePlayersDoNotCompete(int speed, int hungMilliseconds, bool playersCompete, bool accepted)
        {
            var stretch = WalkAllowance.Cost(speed / 2, (byte)speed);
            var owed = 0D;
            for (var walked = 0D; walked < hungMilliseconds; walked += stretch)
            {
                owed = WalkAllowance.OwedAfter(owed, 0, stretch);
            }

            Assert.AreEqual(accepted, WalkAllowance.IsAffordable(owed, stretch, (byte)speed, playersCompete));
        }

        [TestMethod]
        public void ASingleStepIsNeverLongerThanOnePacketCarries()
        {
            var cost = WalkAllowance.Cost(20, 11);
            Assert.IsFalse(WalkAllowance.IsAffordable(cost, cost, 11, false));
        }
    }
}
