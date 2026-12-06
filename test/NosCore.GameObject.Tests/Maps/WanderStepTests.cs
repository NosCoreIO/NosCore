//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Maps
{
    [TestClass]
    public class WanderStepTests
    {
        private const short Home = 10;

        private static GameObject.Map.Map OpenMap()
        {
            var data = new byte[4 + 21 * 21];
            data[0] = 21;
            data[2] = 21;
            return new GameObject.Map.Map { MapId = 1, Data = data };
        }

        private static int Steps(short x1, short y1, short x2, short y2) => Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));

        [TestMethod]
        public void AStepIsOneOrTwoCellsFromWhereTheWalkerStands()
        {
            var map = OpenMap();
            var random = new RandomProvider();
            for (var i = 0; i < 200; i++)
            {
                short x = 11, y = 9;
                Assert.IsTrue(map.TryWanderStep(ref x, ref y, Home, Home, random));
                Assert.IsTrue(Steps(11, 9, x, y) is 1 or 2);
            }
        }

        [TestMethod]
        public void AWalkerThreeCellsFromHomeOnlyStepsCloser()
        {
            var map = OpenMap();
            var random = new RandomProvider();
            for (var i = 0; i < 200; i++)
            {
                short x = 13, y = 8;
                Assert.IsTrue(map.TryWanderStep(ref x, ref y, Home, Home, random));
                Assert.IsTrue(Steps(Home, Home, x, y) < 3);
            }
        }

        [TestMethod]
        public void AWalkerNeverStraysMoreThanFourCellsFromHome()
        {
            var map = OpenMap();
            var random = new RandomProvider();
            short x = Home, y = Home;
            for (var i = 0; i < 2000; i++)
            {
                map.TryWanderStep(ref x, ref y, Home, Home, random);
                Assert.IsTrue(Steps(Home, Home, x, y) <= 4);
            }
        }
    }
}
