//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Collections.Generic;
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
    
        [TestMethod]
        public void AWalkerComesBackOnAnyCellUpToFiveFromHome()
        {
            var map = OpenMap();
            var random = new RandomProvider();
            var seen = new System.Collections.Generic.HashSet<(short, short)>();
            for (var i = 0; i < 2000; i++)
            {
                var cell = map.RespawnCell(Home, Home, random);
                Assert.IsTrue(Steps(Home, Home, cell.X, cell.Y) <= 5);
                seen.Add(cell);
            }

            Assert.IsTrue(seen.Contains((Home - 5, Home + 5)));
            Assert.IsTrue(seen.Count > 100);
        }

        [TestMethod]
        public void AWalkerNeverComesBackInsideAnObstacle()
        {
            var map = OpenMap();
            for (var y = 0; y < 21; y++)
            {
                for (var x = 0; x < 21; x++)
                {
                    if (x != Home || y != Home)
                    {
                        Block(map, x, y);
                    }
                }
            }

            var random = new RandomProvider();
            for (var i = 0; i < 200; i++)
            {
                Assert.AreEqual(((short)Home, (short)Home), map.RespawnCell(Home, Home, random));
            }
        }

        [TestMethod]
        public void AWalkerNeverCutsTheCornerOfAWall()
        {
            var map = OpenMap();
            Block(map, Home + 1, Home + 1);
            var random = new RandomProvider();
            for (var i = 0; i < 2000; i++)
            {
                short x = Home, y = Home;
                Assert.IsTrue(map.TryWanderStep(ref x, ref y, Home, Home, random));
                Assert.AreNotEqual(((short)(Home + 2), (short)(Home + 2)), (x, y));
            }
        }

        [TestMethod]
        public void AWalkerNeverComesBackBehindAWall()
        {
            var map = OpenMap();
            for (var y = 0; y < 21; y++)
            {
                Block(map, Home + 2, y);
            }

            var random = new RandomProvider();
            for (var i = 0; i < 2000; i++)
            {
                Assert.IsTrue(map.RespawnCell(Home, Home, random).X < Home + 2);
            }
        }

        [TestMethod]
        public void ARandomReachableCellIsNeverBehindAWall()
        {
            var map = OpenMap();
            for (var y = 0; y < 21; y++)
            {
                Block(map, Home + 2, y);
            }

            var random = new RandomProvider();
            var seen = new HashSet<(short X, short Y)>();
            for (var i = 0; i < 3000; i++)
            {
                seen.Add(map.RandomReachableCell(random, Home, Home, 100) ?? default);
            }

            Assert.IsTrue(seen.All(c => c.X < Home + 2));
            Assert.AreEqual((Home + 2) * 21, seen.Count);
        }

        private static void Block(GameObject.Map.Map map, int x, int y) => map.Data[4 + y * 21 + x] = 1;
    }
}
