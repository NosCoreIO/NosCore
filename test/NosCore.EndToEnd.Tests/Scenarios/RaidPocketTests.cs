//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class RaidPocketTests
    {
        [TestMethod]
        public async Task OpeningTheRaidPocketListsWhatItHolds()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Seed, 3, 2, NoscorePocketType.Raid);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var opened = alice.Mark();

            await alice.SendAsync(new RaidopenPacket());

            var pocket = await alice.ExpectSinceAsync<InvPacket>(opened, p => p.Type == PocketType.Raid, "the raid pocket");
            var slot = pocket.IvnSubPackets?.Single() ?? throw new AssertFailedException("the raid pocket is empty");
            Assert.AreEqual(((short)2, WorldData.Seed, (short)3), (slot.Slot, slot.VNum, slot.RareAmount));
        }

        [TestMethod]
        public async Task AnEmptyRaidPocketOpensEmpty()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var opened = alice.Mark();

            await alice.SendAsync(new RaidopenPacket());

            var pocket = await alice.ExpectSinceAsync<InvPacket>(opened, p => p.Type == PocketType.Raid, "the raid pocket");
            Assert.AreEqual(0, pocket.IvnSubPackets?.Count ?? 0);
        }
    }
}
