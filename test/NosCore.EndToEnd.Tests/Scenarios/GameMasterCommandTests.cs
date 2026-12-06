//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using DropPacket = NosCore.Packets.ServerPackets.Entities.DropPacket;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class GameMasterCommandTests
    {
        private static async Task<TestClient> GameMasterAsync(short mapId = WorldData.Town, short x = 80, short y = 116)
        {
            var master = await Harness.AddPlayerAsync("Gm", mapId, x, y, authority: AuthorityType.GameMaster);
            var client = Harness.Client(master);
            try
            {
                await client.EnterWorldAsync(master.Slot);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        [TestMethod]
        public async Task AKickedCharacterIsDisconnected()
        {
            await using var gm = await GameMasterAsync();
            var alice = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(alice);
            await client.EnterWorldAsync(alice.Slot);

            await gm.SendAsync(new KickPacket { Name = alice.Name });

            Assert.IsTrue(await client.ClosedWithinAsync(TimeSpan.FromSeconds(10)), "the kicked character is still connected");
        }

        [TestMethod]
        public async Task ACharacterOnAnotherChannelIsKickedToo()
        {
            await using var gm = await GameMasterAsync();
            var bob = await Harness.AddPlayerAsync("Bob");
            await using var client = Harness.Client(bob, channel: 1);
            await client.EnterWorldAsync(bob.Slot);

            await gm.SendAsync(new KickPacket { Name = bob.Name });

            Assert.IsTrue(await client.ClosedWithinAsync(TimeSpan.FromSeconds(10)), "the kicked character is still connected");
        }

        [TestMethod]
        public async Task AnItemTheGameMasterDropsIsTakenByAnyone()
        {
            await using var gm = await GameMasterAsync(WorldData.Meadow, 20, 75);
            await using var carol = await Harness.EnterAsync("Carol", WorldData.Meadow, 21, 75);
            var dropping = carol.Mark();

            await gm.SendAsync(new DropCommandPacket { VNum = WorldData.Seed });

            var drop = await carol.ExpectSinceAsync<DropPacket>(dropping, p => p.VNum == WorldData.Seed, "the dropped seed");
            var picking = carol.Mark();
            await carol.SendAsync(new GetPacket
            {
                PickerType = VisualType.Player, PickerId = carol.CharacterId, VisualId = drop.VisualId, IsDelayed = 0
            });
            await carol.ExpectSinceAsync<IvnPacket>(picking, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.Seed, RareAmount: 1 }, "the seed in Carol's bag");
        }

        [TestMethod]
        public async Task DroppingAnItemThatDoesNotExistSaysSo()
        {
            await using var gm = await GameMasterAsync();
            var dropping = gm.Mark();

            await gm.SendAsync(new DropCommandPacket { VNum = 32000 });

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ItemDoesNotExist },
                await gm.ExpectSinceAsync<MsgiPacket>(dropping, null, "the refusal"));
            Assert.IsTrue(await gm.NoneSinceAsync<DropPacket>(dropping, null, TimeSpan.FromSeconds(1)), "something was dropped");
        }
    }
}
