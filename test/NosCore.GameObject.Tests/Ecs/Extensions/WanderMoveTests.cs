//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    // A monster with no target wanders: once a second it may take a step of one or two cells,
    // announced at once and reached after the walk.
    [TestClass]
    public class WanderMoveTests
    {
        private const short Home = 10;
        private const byte Speed = 10;

        private TestWorld World;
        private MapInstance _map;
        private Mock<IRandomProvider> _random;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
            _map.Map = OpenMap();
            _random = new Mock<IRandomProvider>();
            _random.Setup(r => r.Next(0, 2)).Returns(1);
            _random.Setup(r => r.Next(0, int.MaxValue)).Returns(0);
        }

        [TestMethod]
        public async Task AWanderingMonsterAnnouncesItsStepAndArrivesWhenTheWalkEnds()
        {
            var monster = Spawn(isMoving: true);
            World.Clock.AdvanceSeconds(5);
            var armed = World.Clock.ArmedTimers;

            await WanderAsync(monster);

            var move = _map.LastPackets.OfType<MovePacket>().Single();
            Assert.AreEqual(monster.VisualId, move.VisualEntityId);
            Assert.AreEqual(VisualType.Monster, move.VisualType);
            Assert.AreEqual(Speed, move.Speed);
            Assert.AreNotEqual((Home, Home), (move.MapX, move.MapY));
            Assert.AreEqual((Home, Home), (monster.PositionX, monster.PositionY), "the position follows the walk");
            Assert.IsTrue(monster.LastMove > World.Clock.GetCurrentInstant(), "the next step waits for this walk to end");

            await World.Clock.WhenArmedAsync(armed);
            World.Clock.AdvanceSeconds(1);
            await WaitUntilAsync(() => monster.PositionX == move.MapX && monster.PositionY == move.MapY);
        }

        [TestMethod]
        public async Task ALostCoinFlipKeepsTheMonsterInPlaceForAnotherSecond()
        {
            var monster = Spawn(isMoving: true);
            World.Clock.AdvanceSeconds(5);
            _random.Setup(r => r.Next(0, 2)).Returns(0);

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
            Assert.AreEqual(World.Clock.GetCurrentInstant(), monster.LastMove);
        }

        [TestMethod]
        public async Task AMonsterWaitsASecondBetweenSteps()
        {
            var monster = Spawn(isMoving: true);
            World.Clock.AdvanceSeconds(5);
            monster.LastMove = World.Clock.GetCurrentInstant().Minus(Duration.FromMilliseconds(999));

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
        }

        [TestMethod]
        public async Task AStandingMonsterNeverWanders()
        {
            var monster = Spawn(isMoving: false);
            World.Clock.AdvanceSeconds(5);

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
        }

        [TestMethod]
        public async Task AMonsterWithNoSpeedNeverWanders()
        {
            var monster = Spawn(isMoving: true, speed: 0);
            World.Clock.AdvanceSeconds(5);

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
        }

        [TestMethod]
        public async Task ADeadMonsterNeverWanders()
        {
            var monster = Spawn(isMoving: true);
            monster.IsAlive = false;
            World.Clock.AdvanceSeconds(5);

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
        }

        [TestMethod]
        public async Task AMonsterBoxedInByWallsStaysPut()
        {
            _map.Map = WalledMap();
            var monster = Spawn(isMoving: true);
            World.Clock.AdvanceSeconds(5);

            await WanderAsync(monster);

            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
            Assert.AreEqual((Home, Home), (monster.PositionX, monster.PositionY));
        }

        private Task WanderAsync(MonsterComponentBundle monster) =>
            _map.Executor.RunAsync(() => monster.MoveAsync(World.DistanceCalculator, World.Clock, _random.Object));

        private MonsterComponentBundle Spawn(bool isMoving, byte speed = Speed)
        {
            var monster = _map.SpawnMonster(
                new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 50, Level = 1, Speed = speed, CanWalk = true },
                Home, Home, isMoving);
            monster.LastMove = World.Clock.GetCurrentInstant();
            return monster;
        }

        private static async Task WaitUntilAsync(System.Func<bool> condition)
        {
            for (var i = 0; i < 200 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }

        private static GameObject.Map.Map OpenMap() => Grid(_ => 0);

        private static GameObject.Map.Map WalledMap() =>
            Grid(cell => cell == (Home, Home) ? (byte)0 : (byte)1);

        private static GameObject.Map.Map Grid(System.Func<(short X, short Y), byte> cell)
        {
            var data = new List<byte> { 21, 0, 21, 0 };
            for (short y = 0; y < 21; y++)
            {
                for (short x = 0; x < 21; x++)
                {
                    data.Add(cell((x, y)));
                }
            }

            return new GameObject.Map.Map { MapId = 0, Data = data.ToArray() };
        }
    }
}
