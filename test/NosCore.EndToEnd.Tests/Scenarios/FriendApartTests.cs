//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Friends who are on another map or another channel when one of them acts.
    [TestClass]
    public class FriendApartTests
    {
        private static async Task FriendsAsync(Player one, Player other)
        {
            await using var context = Harness.Database.CreateContext();
            foreach (var (from, to) in new[] { (one, other), (other, one) })
            {
                context.Add(new CharacterRelation
                {
                    CharacterRelationId = Guid.NewGuid(), CharacterId = from.CharacterId, RelatedCharacterId = to.CharacterId,
                    RelationType = CharacterRelationType.Friend
                });
            }

            await context.SaveChangesAsync();
        }

        private static List<FinitSubPacket?> FriendsIn(FinitPacket finit) => finit.SubPackets ?? [];

        private static async Task<TestClient> EnterAsync(Player player, int channel = 0)
        {
            var client = await Harness.EnterAsync(player, channel);
            await client.ExpectSinceAsync<BlinitPacket>(0, null, "the blacklist sent on entering");
            return client;
        }

        [TestMethod]
        public async Task AFriendRequestReachesSomeoneOnAnotherMap()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var alice = await EnterAsync(alicePlayer);
            await using var bob = await EnterAsync(bobPlayer);
            var request = bob.Mark();
            await alice.SendAsync(new FinsPacket { Type = FinsPacketType.Requested, CharacterId = bob.CharacterId });
            await bob.ExpectSinceAsync<Dlgi2Packet>(request, p => p.Question == Game18NConstString.AskBecomeFriend, "the friend request");
            var hers = alice.Mark();

            await bob.SendAsync(new FinsPacket { Type = FinsPacketType.Accepted, CharacterId = alice.CharacterId });

            await alice.ExpectSinceAsync<FinitPacket>(hers, p => FriendsIn(p).Any(f => f?.CharacterId == bob.CharacterId && f.IsOnline),
                "Bob online in her list");
        }

        [TestMethod]
        public async Task SomeoneWhoWhispersFromAnotherChannelCanBeBlacklistedByName()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await using var bob = await EnterAsync(bobPlayer, channel: 1);
            await using var alice = await EnterAsync(alicePlayer);
            var blocking = alice.Mark();

            await alice.SendAsync(new BlPacket { CharacterName = bobPlayer.Name });

            await alice.ExpectSinceAsync<BlinitPacket>(blocking, p => p.SubPackets?.Any(b => b?.RelatedCharacterId == bob.CharacterId) == true,
                "Bob on her blacklist");
        }

        [TestMethod]
        public async Task AFriendOnAnotherChannelIsListedAsOnline()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await EnterAsync(bobPlayer, channel: 1);
            await using var alice = await EnterAsync(alicePlayer);

            var list = await alice.ExpectSinceAsync<FinitPacket>(0, null, "her list on entering");
            Assert.IsTrue(FriendsIn(list).Any(f => f?.CharacterId == bob.CharacterId && f.IsOnline), "Bob is listed online");
        }

        [TestMethod]
        public async Task AFriendWhoComesOnlineWhileOneIsLoadingIsToldAfterTheListOfFriends()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await Harness.ComeBackLoadingAsync(bobPlayer);
            var loading = bob.Mark();
            await using var alice = await EnterAsync(alicePlayer, channel: 1);
            Assert.IsTrue(await bob.NoneSinceAsync<FinfoPacket>(loading, null, TimeSpan.FromSeconds(1)), "nothing is told before the map");

            await bob.FinishLoadingAsync();
            await bob.ExpectSinceAsync<FinfoPacket>(loading,
                p => p.FriendList?.Any(f => f?.CharacterId == alice.CharacterId && f.IsConnected) == true, "her coming online");

            var told = bob.Since(loading).ToList();
            Assert.IsLessThan(told.FindIndex(p => p is FinfoPacket), told.FindIndex(p => p is FinitPacket), "the news follows the list");
        }

        [TestMethod]
        public async Task AFriendMessageReachesAFriendOnAnotherChannel()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await EnterAsync(bobPlayer, channel: 1);
            await using var alice = await EnterAsync(alicePlayer);
            var his = bob.Mark();

            await alice.SendAsync(new BtkPacket { CharacterId = bob.CharacterId, CharacterName = "Bob", Message = "over here" });

            await bob.ExpectSinceAsync<TalkPacket>(his, p => p.CharacterId == alice.CharacterId && p.Message == "over here", "her message");
        }

        [TestMethod]
        public async Task DeletingAFriendOnAnotherChannelTakesHerFromHisList()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await EnterAsync(bobPlayer, channel: 1);
            await using var alice = await EnterAsync(alicePlayer);
            var his = bob.Mark();

            await alice.SendAsync(new FdelPacket { CharacterId = bob.CharacterId });

            await bob.ExpectSinceAsync<FinitPacket>(his, p => FriendsIn(p).Count == 0, "his list without her");
        }

        [TestMethod]
        public async Task DeletingAFriendOnAnotherMapTakesHerFromHisList()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await EnterAsync(bobPlayer);
            await using var alice = await EnterAsync(alicePlayer);
            var his = bob.Mark();

            await alice.SendAsync(new FdelPacket { CharacterId = bob.CharacterId });

            await bob.ExpectSinceAsync<FinitPacket>(his, p => FriendsIn(p).Count == 0, "his list without her");
        }

        [TestMethod]
        public async Task FriendsAreToldOfSomeoneWhoNeverArrivesOnTheChannelTheyMovedTo()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116, authority: AuthorityType.GameMaster);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await FriendsAsync(alicePlayer, bobPlayer);
            await using var bob = await EnterAsync(bobPlayer, channel: 1);
            await using var alice = await EnterAsync(alicePlayer);
            var moving = bob.Mark();
            await alice.SendAsync(new ChangeChannelPacket { ChannelNumber = 2 });
            await alice.ExpectAsync<MzPacket>(null, "the channel to move to");

            await alice.LoseConnectionAsync();

            await bob.ExpectSinceAsync<FinfoPacket>(moving,
                p => p.FriendList?.Any(f => f?.CharacterId == alice.CharacterId && !f.IsConnected) == true, "her going offline",
                TimeSpan.FromSeconds(40));
        }
    }
}
