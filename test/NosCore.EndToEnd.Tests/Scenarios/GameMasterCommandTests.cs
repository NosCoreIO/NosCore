//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Shop;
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
            return await Harness.EnterAsync(master);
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

        [TestMethod]
        public async Task ACommandWithAWrongValueIsAnsweredWithItsArguments()
        {
            await using var gm = await GameMasterAsync();
            var typing = gm.Mark();

            await gm.SendAsync(new SetLevelCommandPacket { Level = 0 });

            var told = await gm.ExpectSinceAsync<SayPacket>(typing, null, "the arguments of the command");
            Assert.AreEqual(new SetLevelCommandPacket().Help(), told.Message);
        }

        [TestMethod]
        public async Task AModeratorIsShownTheirOwnCommandsAndAPlayerNone()
        {
            var moderator = await Harness.AddPlayerAsync("Mod", authority: AuthorityType.Moderator);
            await using var mod = await Harness.EnterAsync(moderator);
            await using var player = await Harness.EnterAsync("Alice");
            var asking = (Mod: mod.Mark(), Player: player.Mark());

            await mod.SendAsync(new HelpPacket());
            await player.SendAsync(new HelpPacket());
            await player.SendAsync(new SetLevelCommandPacket { Level = 0 });

            await mod.ExpectSinceAsync<SayPacket>(asking.Mod, p => p.Message == new BanPacket().Help(), "how to ban");
            Assert.IsTrue(await mod.NoneSinceAsync<SayPacket>(asking.Mod, p => p.Message == new SetLevelCommandPacket().Help(), TimeSpan.FromSeconds(1)),
                "a moderator was shown a game master's command");
            Assert.IsTrue(await player.NoneSinceAsync<SayPacket>(asking.Player, null, TimeSpan.FromSeconds(1)), "a player was answered");
        }

        [TestMethod]
        public async Task AGiftWaitsForAPlayerWhoIsNotLoggedIn()
        {
            await using var gm = await GameMasterAsync();
            var bob = await Harness.AddPlayerAsync("Bob");
            var giving = gm.Mark();

            await gm.SendAsync(new GiftPacket { VNum = WorldData.Seed, Amount = 5, CharacterName = bob.Name });

            await gm.ExpectSinceAsync<SayiPacket>(giving, p => p.Message == Game18NConstString.GiftDelivered, "the gift on its way");
            await using var client = await Harness.EnterAsync(bob);
            await client.ExpectSinceAsync<ParcelPacket>(0, p => p.ParcelAttachment is { AttachmentVNum: WorldData.Seed, AttachmentAmount: 5 }, "the gift");
        }

        [TestMethod]
        public async Task AKeeperWhoIsKickedLosesNothingFromTheirShop()
        {
            await using var gm = await GameMasterAsync(WorldData.Market, 40, 72);
            var alice = await Harness.AddPlayerAsync("Alice", WorldData.Market, 41, 72);
            await Harness.GiveAsync(alice, WorldData.Seed, 7);
            await using var keeper = await Harness.EnterAsync(alice);
            var opening = gm.Mark();
            await keeper.SendAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open,
                Name = "Seeds",
                ItemList = [new MShopItemSubPacket { Type = PocketType.Etc, Slot = 0, Amount = 5, Price = 10 }],
            });
            await gm.ExpectSinceAsync<ShopPacket>(opening, p => p.VisualId == alice.CharacterId && p.IsOpen, "the shop of Alice");

            var paying = keeper.Mark();
            await gm.SendAsync(new SetGoldCommandPacket { Gold = 300, Name = alice.Name });
            await keeper.ExpectSinceAsync<GoldPacket>(paying, p => p.Gold == 300, "the new gold");
            await gm.SendAsync(new KickPacket { Name = alice.Name });

            Assert.IsTrue(await keeper.ClosedWithinAsync(TimeSpan.FromSeconds(10)), "the kicked keeper is still connected");
            await gm.ExpectSinceAsync<ShopPacket>(opening, p => p.VisualId == alice.CharacterId && !p.IsOpen, "the shop taken down");
            await using var back = await Harness.EnterAsync(alice);
            await back.ExpectSinceAsync<GoldPacket>(0, p => p.Gold == 300, "the gold kept");
            await back.ExpectSinceAsync<InvPacket>(0, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(item => item is { Slot: 0, VNum: WorldData.Seed, RareAmount: 7 }) == true, "the seeds kept");
        }
    }
}
