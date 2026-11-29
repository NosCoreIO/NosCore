//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MapItemGenerationService
{
    [TestClass]
    public class ItemThrowServiceTests
    {
        private const short Box = 1013;
        private static readonly Spot Boss = new(5, 5);

        private TestWorld World;
        private MapInstance _map;
        private readonly List<IPacket> _seen = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            var watchers = new Mock<ISessionGroup>();
            watchers.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(_seen.AddRange).Returns(Task.CompletedTask);
            watchers.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => _seen.AddRange(packets)).Returns(Task.CompletedTask);
            _map.Sessions = watchers.Object;
        }

        [TestMethod]
        public async Task ThrownLootFliesFromTheSpotToWhereItLands()
        {
            await new Spec("Each thrown pile flies from the spot to the cell it lands on, as the item that lies there")
                .Given(TheThrowLands_CellsAway, 2)
                .WhenAsync(Throwing_PilesOf_Async, 2, 3)
                .Then(TwoPilesFlewFromTheSpotTo_, new Spot(7, 7))
                .And(EachThrowIsTheItemOnTheGround)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryPileLandsOnTheMap()
        {
            await new Spec("Each pile of each thrown item is thrown on its own")
                .Given(TheThrowLands_CellsAway, 2)
                .WhenAsync(Throwing_PilesOf_And_PilesOf_Async, 2, 1012, 1, 1013)
                .Then(TheThrowsShouldBe_, new short[] { 1012, 1012, 1013 })
                .And(EveryThrowShouldLandAt_, (short)7, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAmountAboveAStackIsCapped()
        {
            await new Spec("A pile bigger than a stack is thrown as a single full stack")
                .Given(TheThrowLands_CellsAway, 2)
                .WhenAsync(ThrowingOnePileOf_Async, 100_000)
                .Then(TheOnlyThrowShouldHold_, short.MaxValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AThrowWithNowhereToLandFallsOnTheSpot()
        {
            await new Spec("When every try lands on a blocked cell the item falls where it was thrown from")
                .Given(TheThrowLands_CellsAway, 0)
                .WhenAsync(ThrowingFromABlockedCellAsync)
                .Then(EveryThrowShouldLandAt_, (short)2, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlacedItemLiesExactlyWhereItWasPut()
        {
            await new Spec("A placed item is one item dropped on the given cell")
                .Given(TheThrowLands_CellsAway, 3)
                .WhenAsync(PlacingAnItemAt_Async, (short)5, (short)6)
                .Then(TheOnlyDropShouldBe_, new DropPacket { VNum = 1012, PositionX = 5, PositionY = 6, Amount = 1 })
                .ExecuteAsync();
        }

        private void TheThrowLands_CellsAway(int cells) =>
            World.Random.Setup(s => s.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(cells);

        private Task Throwing_PilesOf_Async(int piles, int amount) =>
            World.Create<ItemThrowService>().ThrowAsync(_map, Boss, 4, [new ItemPile(Box, (short)piles, amount)]);

        private void TwoPilesFlewFromTheSpotTo_(Spot landing)
        {
            var throws = _seen.OfType<ThrowPacket>().ToList();
            Assert.AreEqual(2, throws.Count);
            foreach (var thrown in throws)
            {
                PacketAssert.AreEqual(new ThrowPacket
                {
                    VNum = Box,
                    VisualId = thrown.VisualId,
                    FromX = Boss.X,
                    FromY = Boss.Y,
                    ToX = landing.X,
                    ToY = landing.Y,
                    Amount = 3
                }, thrown);
            }

            Assert.IsFalse(_seen.OfType<DropPacket>().Any());
        }

        private void EachThrowIsTheItemOnTheGround()
        {
            foreach (var thrown in _seen.OfType<ThrowPacket>())
            {
                var item = _map.TryGetMapItem(thrown.VisualId);
                Assert.IsNotNull(item);
                Assert.AreEqual(Box, item.Value.VNum);
                Assert.AreEqual(thrown.ToX, item.Value.PositionX);
                Assert.AreEqual(thrown.ToY, item.Value.PositionY);
            }
        }

        private Task Throwing_PilesOf_And_PilesOf_Async(int firstPiles, int firstVNum, int secondPiles, int secondVNum) =>
            World.Create<ItemThrowService>().ThrowAsync(_map, Boss, 4,
                [new ItemPile((short)firstVNum, (short)firstPiles, 1), new ItemPile((short)secondVNum, (short)secondPiles, 1)]);

        private Task ThrowingOnePileOf_Async(int amount) =>
            World.Create<ItemThrowService>().ThrowAsync(_map, Boss, 4, [new ItemPile(Box, 1, amount)]);

        private Task ThrowingFromABlockedCellAsync() =>
            World.Create<ItemThrowService>().ThrowAsync(_map, new Spot(2, 2), 4, [new ItemPile(Box, 1, 1)]);

        private Task PlacingAnItemAt_Async(short x, short y) =>
            World.Create<ItemThrowService>().PlaceAsync(_map, new Spot(x, y), 1012);

        private void TheThrowsShouldBe_(short[] vnums) =>
            CollectionAssert.AreEqual(vnums, _seen.OfType<ThrowPacket>().Select(t => t.VNum).ToArray());

        private void EveryThrowShouldLandAt_(short x, short y)
        {
            var throws = _seen.OfType<ThrowPacket>().ToList();
            Assert.IsTrue(throws.Count > 0);
            Assert.IsTrue(throws.All(t => t.ToX == x && t.ToY == y));
        }

        private void TheOnlyThrowShouldHold_(short amount) => Assert.AreEqual(amount, _seen.OfType<ThrowPacket>().Single().Amount);

        private void TheOnlyDropShouldBe_(DropPacket expected)
        {
            var drop = _seen.OfType<DropPacket>().Single();
            expected.VisualId = drop.VisualId;
            PacketAssert.AreEqual(expected, drop);
        }
    }
}
