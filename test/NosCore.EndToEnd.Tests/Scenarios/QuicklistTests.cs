//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Quicklist;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class QuicklistTests
    {
        private const short SkillIcon = 1;
        private const short IconVNum = 200;

        private static QsetPacket Set(short bar, short slot) => new()
        {
            Type = QSetType.Set, OriginQuickList = bar, OriginQuickListSlot = slot, FirstData = SkillIcon, SecondData = IconVNum
        };

        private static QsetClientPacket Shown(short bar, short slot) => new()
        {
            OriginQuickList = bar, OriginQuickListSlot = slot,
            Data = new QsetClientSubPacket { Type = QSetType.Set, OriginQuickList = SkillIcon, OriginQuickListSlot = IconVNum, Data = 0 }
        };

        private static QsetClientPacket Emptied(short bar, short slot) => new()
        {
            OriginQuickList = bar, OriginQuickListSlot = slot,
            Data = new QsetClientSubPacket { Type = QSetType.Reset, OriginQuickList = 7, OriginQuickListSlot = null, Data = 0 }
        };

        private static async Task<QsetClientPacket> SetAsync(TestClient client, short bar, short slot)
        {
            var mark = client.Mark();
            await client.SendAsync(Set(bar, slot));
            return await client.ExpectSinceAsync<QsetClientPacket>(mark, null, "the icon on the quickbar");
        }

        [TestMethod]
        public async Task AnIconPutOnTheQuickbarIsShownThere()
        {
            await using var alice = await Harness.EnterAsync("Alice");

            PacketAssert.AreEqual(Shown(0, 3), await SetAsync(alice, 0, 3));
        }

        [TestMethod]
        public async Task AnIconMovedToAnEmptySlotLeavesItsOldSlotEmpty()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            await SetAsync(alice, 0, 3);
            var moved = alice.Mark();

            await alice.SendAsync(new QsetPacket { Type = QSetType.Move, OriginQuickList = 1, OriginQuickListSlot = 5, FirstData = 0, SecondData = 3 });

            await alice.ExpectSinceAsync<QsetClientPacket>(moved, p => PacketAssert.Matches(Shown(1, 5), p), "the icon in its new slot");
            await alice.ExpectSinceAsync<QsetClientPacket>(moved, p => PacketAssert.Matches(Emptied(0, 3), p), "the old slot emptied");
        }

        [TestMethod]
        public async Task ARemovedIconLeavesTheSlotEmpty()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            await SetAsync(alice, 0, 3);
            var removed = alice.Mark();

            await alice.SendAsync(new QsetPacket { Type = QSetType.Remove, OriginQuickList = 0, OriginQuickListSlot = 3 });

            PacketAssert.AreEqual(Emptied(0, 3), await alice.ExpectSinceAsync<QsetClientPacket>(removed));
        }

        [TestMethod]
        public async Task TheQuickbarIsThereAfterComingBack()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await SetAsync(alice, 1, 4);
            }

            await using var back = await Harness.ComeBackAsync(player);

            var bar = back.Received.OfType<QSlotPacket>().Single(p => p.Slot == 1);
            PacketAssert.AreEqual(new QsetClientSubPacket { Type = QSetType.Set, OriginQuickList = SkillIcon, OriginQuickListSlot = IconVNum },
                bar.Data?[4]);
        }
    }
}
