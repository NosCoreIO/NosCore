//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // A party hunting together: whose hunt a kill counts for, and whose turn a drop is when a member is elsewhere.
    [TestClass]
    public class PartyHuntTests
    {
        private static Func<InPacket, bool> PreyOnTheMap =>
            packet => packet.VisualType == VisualType.Monster && packet.VNum == WorldData.PreyVNum.ToString(CultureInfo.InvariantCulture)
                && packet.VisualId == WorldData.Prey;

        private static async Task<(DropPacket Drop, int Fell)> KillPreyAsync(TestClient killer, int since)
        {
            await killer.ExpectSinceAsync(since, PreyOnTheMap, "the prey on the map");
            var (_, cast) = await Steps.KillAsync(killer, WorldData.Prey);
            var drop = await killer.ExpectSinceAsync<DropPacket>(cast, p => p.VNum == WorldData.Pebble, "what it left");
            var fell = killer.Mark();
            await killer.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == 0, "the skill spent and ready again");
            return (drop, fell);
        }

        private static async Task GroupAsync(TestClient inviter, TestClient newcomer)
        {
            await inviter.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = newcomer.CharacterId });
            await newcomer.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted } yes
                && yes.CharacterId == inviter.CharacterId, "the group invitation");
            var joined = inviter.Mark();
            await newcomer.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = inviter.CharacterId });
            await inviter.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == 2, "the group of two");
            await newcomer.ExpectAsync<PinitPacket>(p => p.GroupSize == 2, "the group of two");
        }

        private static Func<MsgiPacket, bool> QuestComplete => packet => packet.Message == Game18NConstString.QuestComplete;

        [TestMethod]
        public async Task AMemberWhoNeverHitThePreyStillCountsThePartysKillForTheirHunt()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            var hunter = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 32, 72);
            await Harness.GiveQuestAsync(hunter, WorldData.PreyQuest);
            await using var bob = await Harness.EnterAsync(hunter);
            await GroupAsync(alice, bob);
            await alice.ExpectSinceAsync(0, PreyOnTheMap, "the prey on the map");
            var watched = bob.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            await bob.ExpectSinceAsync(watched, QuestComplete, "the hunt done by the party's kill", TimeSpan.FromSeconds(10));
        }

        [TestMethod]
        public async Task AMemberOnAnotherMapCountsThePartysKillToo()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            var hunter = await Harness.AddPlayerAsync("Bob");
            await Harness.GiveQuestAsync(hunter, WorldData.PreyQuest);
            await using var bob = await Harness.EnterAsync(hunter);
            await GroupAsync(alice, bob);
            await alice.ExpectSinceAsync(0, PreyOnTheMap, "the prey on the map");
            var watched = bob.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            await bob.ExpectSinceAsync(watched, QuestComplete, "the hunt done by the party's kill on another map", TimeSpan.FromSeconds(10));
        }

        [TestMethod]
        public async Task AMemberOnAnotherMapHearsOfWhatThePartysKillLeft()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob");
            await GroupAsync(alice, bob);
            await ShareTheLootAsync(alice, bob);
            var watched = bob.Mark();

            var (drop, _) = await KillPreyAsync(alice, 0);

            Assert.IsNull(drop.OwnerId, "a party drop is shown as nobody's");
            await bob.ExpectSinceAsync<Sayi2Packet>(watched, p => p.Message == Game18NConstString.GroupPriority
                && Equals(p.Game18NArguments[0], (long)WorldData.Pebble), "the drop told to the member elsewhere");
        }

        // Whichever of the two leads asks, the other one being refused.
        private static async Task ShareTheLootAsync(TestClient one, TestClient other)
        {
            var asked = one.Mark();
            var shared = other.Mark();
            await one.SendAsync(new GopPacket { Option = GopPacketType.GroupSharing, IsActive = false });
            var answer = await one.ExpectSinceAsync<IPacket>(asked, p => p is MsgiPacket { Message: Game18NConstString.ShareAsGroupChanged }
                || p is InfoiPacket { Message: Game18NConstString.CanNotChangeGroupMode }, "the answer to the loot mode");
            if (answer is InfoiPacket)
            {
                await other.SendAsync(new GopPacket { Option = GopPacketType.GroupSharing, IsActive = false });
            }

            await other.ExpectSinceAsync<MsgiPacket>(shared, p => p.Message == Game18NConstString.ShareAsGroupChanged, "the new way of looting");
        }

        [TestMethod]
        public async Task LootInTurnPassesOverAMemberOnAnotherMap()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob");
            await GroupAsync(alice, bob);

            var (first, again) = await KillPreyAsync(alice, 0);
            var (second, _) = await KillPreyAsync(alice, again);

            Assert.AreEqual(alice.CharacterId, first.OwnerId, "the only member near the kill gets the first drop");
            Assert.AreEqual(alice.CharacterId, second.OwnerId, "and the second");
        }

        [TestMethod]
        public async Task LootInTurnPassesOverAMemberFarFromTheKill()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 95, 5);
            await GroupAsync(alice, bob);

            var (first, again) = await KillPreyAsync(alice, 0);
            var (second, _) = await KillPreyAsync(alice, again);

            Assert.AreEqual(alice.CharacterId, first.OwnerId, "the only member near the kill gets the first drop");
            Assert.AreEqual(alice.CharacterId, second.OwnerId, "and the second");
        }

        [TestMethod]
        public async Task ADropHeldForAMemberWhoLeftThePartyIsNoLongerThePartys()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71, channel: ArenaTests.OwnClock);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 31, 71, channel: ArenaTests.OwnClock);
            await GroupAsync(alice, bob);
            var (drop, fell) = await KillPreyAsync(alice, 0);
            if (drop.OwnerId != bob.CharacterId)
            {
                (drop, _) = await KillPreyAsync(alice, fell);
            }

            Assert.AreEqual(bob.CharacterId, drop.OwnerId, "one of the two drops was Bob's turn");
            var left = alice.Mark();
            await bob.SendAsync(new PleavePacket());
            await alice.ExpectSinceAsync<PinitPacket>(left, p => p.GroupSize == 0, "Alice on her own");
            await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(1));
            var refused = alice.Mark();

            await alice.SendAsync(new GetPacket { PickerType = VisualType.Player, PickerId = alice.CharacterId, VisualId = drop.VisualId, IsDelayed = 0 });

            await alice.ExpectSinceAsync<SayiPacket>(refused, p => p.VisualId == alice.CharacterId && p.Message == Game18NConstString.UnableToPickUp,
                "the drop is Bob's alone now");
        }
    }
}
