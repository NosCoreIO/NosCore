//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.ItemStorage;

namespace NosCore.GameObject.Tests.Services.ItemStorage
{
    [TestClass]
    public class SlotStorageHelperTests
    {
        private sealed record Stored(short Slot);

        private static short? FreeSlot(int maxSlots, params short[] taken) =>
            SlotStorageHelper.FindFreeSlot(taken.Select(s => new Stored(s)), s => s.Slot, maxSlots);

        [TestMethod]
        public void AnEmptyStorageGivesTheFirstSlot() => Assert.AreEqual((short?)0, FreeSlot(5));

        [TestMethod]
        public void TheLowestGapIsChosen() => Assert.AreEqual((short?)1, FreeSlot(5, 0, 2, 3));

        [TestMethod]
        public void TheSlotAfterTheLastTakenOneIsChosenWhenThereIsNoGap() =>
            Assert.AreEqual((short?)3, FreeSlot(5, 2, 0, 1));

        [TestMethod]
        public void AFullStorageHasNoFreeSlot() => Assert.IsNull(FreeSlot(3, 0, 1, 2));

        [TestMethod]
        public void ItemsBeyondTheCapacityDoNotFreeASlot() => Assert.IsNull(FreeSlot(2, 0, 1, 7));

        [TestMethod]
        public void AStorageWithoutCapacityHasNoFreeSlot() => Assert.IsNull(FreeSlot(0));

        [TestMethod]
        public void ACapacityPastTheSlotRangeIsRefused() => Assert.IsNull(FreeSlot(short.MaxValue + 1));
    }
}
