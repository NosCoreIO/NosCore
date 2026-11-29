//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Instances.Abstractions;
using System.Linq;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class InstanceDefinitionBuilderTests
    {
        [TestMethod]
        public void AnInstanceReadsAsOneSentencePerFact()
        {
            var definition = InstanceDefinitionBuilder
                .Named(id: 3, label: "Cuby", title: "Mother Cuby")
                .ForLevels(20, 45)
                .StartingAt(12, 34)
                .WithRoom(2004, out var entrance)
                .WithRoom(2005, out var lair, indexX: 1)
                .Requiring(1000, 2)
                .Build();

            Assert.AreEqual("Cuby", definition.Label);
            Assert.AreEqual(20, definition.LevelMinimum);
            Assert.AreEqual(2, definition.Rooms.Count);
            Assert.AreEqual(1000, definition.RequiredItems.Single().VNum);

            // Keys are handed out, not written down: the compiler carries what the XML did not.
            Assert.AreNotEqual(entrance, lair);
            Assert.AreEqual(2004, definition.Rooms.Single(s => s.Key == entrance).VNum);
            Assert.AreEqual(2005, definition.Rooms.Single(s => s.Key == lair).VNum);
        }

        [TestMethod]
        public void GoldPerKillAddsToTheFixedGoldForEachKill()
        {
            var definition = InstanceDefinitionBuilder.Named(1, "Gold", "Gold")
                .WithGold(100)
                .WithGoldPerKill(60)
                .Build();

            Assert.AreEqual(100, definition.GoldFor(0));
            Assert.AreEqual(100 + 60 * 77, definition.GoldFor(77));
        }

        [TestMethod]
        public void GoldPerKillMayCarryAFractionAndTheChestRoundsItsTotalDown()
        {
            // Two official clears of time-space 69: 66 kills paid 15 932 gold and 69 kills paid 16 656.
            var definition = InstanceDefinitionBuilder.Named(69, "Treekun", "Treekun")
                .WithGoldPerKill(241.4m)
                .Build();

            Assert.AreEqual(15932, definition.GoldFor(66));
            Assert.AreEqual(16656, definition.GoldFor(69));
        }

        [TestMethod]
        public void AnInstanceThatGivesNothingIsStillAnInstance()
        {
            var definition = InstanceDefinitionBuilder.Named(1, "Empty", "Empty")
                .WithRoom(2004, out _)
                .Build();

            Assert.AreEqual(0, definition.RequiredItems.Count);
            Assert.AreEqual(1, definition.Rooms.Count);
        }

        [TestMethod]
        public void TheRoomsKeepTheOrderTheyWereWrittenIn()
        {
            // The first room is where the party lands, so order is the author's.
            var definition = InstanceDefinitionBuilder.Named(1, "Three", "Three")
                .WithRoom(30, out _)
                .WithRoom(10, out _)
                .WithRoom(20, out _)
                .Build();

            CollectionAssert.AreEqual(new short[] { 30, 10, 20 },
                definition.Rooms.Select(s => s.VNum).ToArray());
        }

        [TestMethod]
        public void ADefinitionDoesNotGrowWhenTheBuilderIsUsedAgain()
        {
            var builder = InstanceDefinitionBuilder.Named(1, "First", "First")
                .WithRoom(2004, out _)
                .Requiring(1030, 5);

            var first = builder.Build();

            builder.WithRoom(2005, out _).Requiring(1031, 1);
            var second = builder.Build();

            Assert.AreEqual(1, first.Rooms.Count);
            Assert.AreEqual(1, first.RequiredItems.Count);
            Assert.AreEqual(2, second.Rooms.Count);
            Assert.AreEqual(2, second.RequiredItems.Count);
        }
    }
}
