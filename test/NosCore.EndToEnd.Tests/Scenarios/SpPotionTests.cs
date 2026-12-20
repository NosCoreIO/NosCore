//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SpPotionTests
    {
        private static UseItemPacket UseFirstSlot(TestClient client) => new()
        {
            VisualType = VisualType.Player, VisualId = client.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
        };

        [TestMethod]
        public async Task ABasicSpPotionFillsTheBasicBarAndLeavesTheAdditionalOne()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.SpPoint = 2_500;
                c.SpAdditionPoint = 0;
                // Dated past any day the test clock reaches, so logging in does not refill the points.
                c.SpPointsRefilledAt = SystemClock.Instance.GetCurrentInstant() + Duration.FromDays(365);
            });
            await Harness.GiveAsync(player, WorldData.BasicSpPotion, 1, pocket: NoscorePocketType.Main);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var used = alice.Mark();
            await alice.SendAsync(UseFirstSlot(alice));

            var points = await alice.ExpectSinceAsync<SpPacket>(used, null, "the specialist bars");
            Assert.AreEqual(10_000, points.SpPoint);
            Assert.AreEqual(0, points.AdditionalPoint);
            await alice.ExpectSinceAsync<MsgiPacket>(used, p => p.Message == Game18NConstString.AddedTenThousandSpecialistPoint,
                "10000 basic SP have been added");
            await alice.ExpectSinceAsync<IvnPacket>(used, p => p.Type == PocketType.Main
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: 0 or -1 }, "the potion used up");
        }

        [TestMethod]
        public async Task ABasicSpPotionIsRefusedWhenTheBasicBarIsFull()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.SpPoint = 10_000;
                c.SpAdditionPoint = 0;
            });
            await Harness.GiveAsync(player, WorldData.BasicSpPotion, 1, pocket: NoscorePocketType.Main);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var used = alice.Mark();
            await alice.SendAsync(UseFirstSlot(alice));

            await alice.ExpectSinceAsync<MsgiPacket>(used, p => p.Message == Game18NConstString.CannotBeUsedExceedsCapacity,
                "the refusal");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(used, null, TimeSpan.FromSeconds(1)), "the potion stays in the bag");
        }

        [TestMethod]
        public async Task ASpecialistPointPotionSaysHowManyPointsItGave()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.SpPoint = 10_000;
                c.SpAdditionPoint = 0;
            });
            await Harness.GiveAsync(player, WorldData.SpecialistPointPotion, 1, pocket: NoscorePocketType.Main);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var used = alice.Mark();
            await alice.SendAsync(UseFirstSlot(alice));

            var points = await alice.ExpectSinceAsync<SpPacket>(used, null, "the specialist bars");
            Assert.AreEqual(WorldData.SpPotionPoints, points.AdditionalPoint);
            Assert.AreEqual(10_000, points.SpPoint);
            await alice.ExpectSinceAsync<MsgiPacket>(used, p => p.Message == Game18NConstString.ReceiveSpecialistPoints,
                "you receive specialist points");
        }
    }
}
