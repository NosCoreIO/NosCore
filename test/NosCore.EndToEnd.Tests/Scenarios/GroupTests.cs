//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Data.CommandPackets;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class GroupTests
    {
        private const int MostHp = 221;

        private static Func<InfoiPacket, bool> Told(Game18NConstString message) => packet => packet.Message == message;

        private static Func<MsgiPacket, bool> Announced(Game18NConstString message) => packet => packet.Message == message;

        private static Func<PinitPacket, bool> GroupOf(int size) => packet => packet.GroupSize == size;

        private static long[] Members(PinitPacket pinit) =>
            (pinit.PinitSubPackets ?? []).OfType<PinitSubPacket>().Select(member => member.VisualId).OrderBy(id => id).ToArray();

        private static long[] Ids(params TestClient[] clients) => clients.Select(c => c.CharacterId).OrderBy(id => id).ToArray();

        private static PjoinPacket Join(GroupRequestType type, TestClient other) => new() { RequestType = type, CharacterId = other.CharacterId };

        private static Func<Dlgi2Packet, bool> InvitedBy(TestClient other) =>
            packet => packet.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted } yes && yes.CharacterId == other.CharacterId;

        private static Func<PstPacket, bool> BarsOf(TestClient member) =>
            packet => packet.Type == VisualType.Player && packet.VisualId == member.CharacterId;

        private static Func<PidxPacket, bool> Ungrouped(TestClient player) =>
            packet => packet.GroupId == null && packet.SubPackets?.SingleOrDefault()?.VisualId == player.CharacterId;

        private static readonly GopPacket ShareTheLoot = new() { Option = GopPacketType.GroupSharing, IsActive = false };

        // The newcomer joins whatever group the inviter is in; the group is then of the given size.
        private static async Task InviteAsync(TestClient inviter, TestClient newcomer, int size)
        {
            await inviter.SendAsync(Join(GroupRequestType.Invited, newcomer));
            await newcomer.ExpectAsync(InvitedBy(inviter), "the group invitation");
            var joined = inviter.Mark();
            var accepted = newcomer.Mark();
            await newcomer.SendAsync(Join(GroupRequestType.Accepted, inviter));
            await inviter.ExpectSinceAsync(joined, GroupOf(size), $"the group of {size}");
            await newcomer.ExpectSinceAsync(accepted, GroupOf(size), $"the group of {size}");
        }

        private static async Task<string?> HeardAsync(TestClient listener) => (await listener.ExpectAsync<SpeakPacket>()).Message;

        [TestMethod]
        public async Task TheOneInvitedIsAskedAndTheInviterIsToldWhoWasAsked()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);

            await alice.SendAsync(Join(GroupRequestType.Invited, bob));

            var asked = await bob.ExpectAsync<Dlgi2Packet>();
            Assert.IsTrue(InvitedBy(alice)(asked), "the invitation to accept");
            Assert.IsTrue(asked.NoPacket is PjoinPacket { RequestType: GroupRequestType.Declined } no && no.CharacterId == alice.CharacterId,
                "and to decline");
            var told = await alice.ExpectAsync<Infoi2Packet>();
            Assert.AreEqual((Game18NConstString.YouInvitedToGroup, (byte)1), (told.Message, told.ArgumentType));
            StringAssert.StartsWith(told.Game18NArguments[0].ToString(), "Bob");
        }

        [TestMethod]
        public async Task APartyFormsWhenTheInvitationIsAnsweredSeveralMinutesLater()
        {
            const int channel = 1;
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116, channel: channel);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116, channel: channel);
            await alice.SendAsync(Join(GroupRequestType.Invited, bob));
            await bob.ExpectAsync(InvitedBy(alice), "the group invitation");
            await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromSeconds(332));
            var formed = alice.Mark();
            var joined = bob.Mark();

            await bob.SendAsync(Join(GroupRequestType.Accepted, alice));

            CollectionAssert.AreEqual(Ids(alice, bob), Members(await alice.ExpectSinceAsync(formed, GroupOf(2), "the group of two")));
            CollectionAssert.AreEqual(Ids(alice, bob), Members(await bob.ExpectSinceAsync(joined, GroupOf(2), "the group of two")));
        }

        [TestMethod]
        [DataRow(false, true, DisplayName = "the original question still admits Bob after Carol joins Alice")]
        [DataRow(true, true, DisplayName = "Yes then No admits Bob and tells Alice about the refusal")]
        [DataRow(true, false, DisplayName = "No then Yes leaves Bob outside the group")]
        public async Task AnsweringAfterTheInviterFormsAParty(bool askAgain, bool acceptNewest)
        {
            const int channel = 1;
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116, channel: channel);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116, channel: channel);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116, channel: channel);
            await alice.SendAsync(Join(GroupRequestType.Invited, bob));
            await bob.ExpectAsync(InvitedBy(alice), "the first invitation");
            await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromSeconds(10));
            await InviteAsync(alice, carol, 2);
            if (askAgain)
            {
                await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromSeconds(10));
                var again = bob.Mark();
                await alice.SendAsync(Join(GroupRequestType.Invited, bob));
                await bob.ExpectSinceAsync(again, InvitedBy(alice), "the second invitation");
            }

            var asked = alice.Mark();
            var answering = bob.Mark();
            var waiting = carol.Mark();

            if (acceptNewest)
            {
                await bob.SendAsync(Join(GroupRequestType.Accepted, alice));
                var three = Ids(alice, bob, carol);
                CollectionAssert.AreEqual(three, Members(await alice.ExpectSinceAsync(asked, GroupOf(3), "Alice sees all three")));
                CollectionAssert.AreEqual(three, Members(await bob.ExpectSinceAsync(answering, GroupOf(3), "Bob sees all three")));
                CollectionAssert.AreEqual(three, Members(await carol.ExpectSinceAsync(waiting, GroupOf(3), "Carol sees all three")));
                if (!askAgain)
                {
                    return;
                }
            }

            await bob.SendAsync(Join(GroupRequestType.Declined, alice));
            var refusal = await alice.ExpectSinceAsync<Sayi2Packet>(asked, p => p.Message == Game18NConstString.GroupInviteRejected,
                "the inviter reads the refusal");
            StringAssert.StartsWith(refusal.Game18NArguments[0].ToString(), "Bob");
            if (!acceptNewest)
            {
                await bob.SendAsync(Join(GroupRequestType.Accepted, alice));
                Assert.IsTrue(await alice.NoneSinceAsync(asked, GroupOf(3), TimeSpan.FromSeconds(1)), "the earlier Yes cannot add Bob");
            }
        }

        [TestMethod]
        public async Task AnsweringAfterTheInviterConfirmsABlockFormsNoParty()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await alice.SendAsync(Join(GroupRequestType.Invited, bob));
            await bob.ExpectAsync(InvitedBy(alice), "the group invitation");
            await alice.SendAsync(new BlInsPacket { CharacterId = bob.CharacterId });
            await alice.ExpectAsync(Told(Game18NConstString.CharacterBlacklisted), "the block confirmed");
            var blocked = alice.Mark();

            await bob.SendAsync(Join(GroupRequestType.Accepted, alice));

            Assert.IsTrue(await alice.NoneSinceAsync(blocked, GroupOf(2), TimeSpan.FromSeconds(1)), "the old invitation is gone");
        }

        [TestMethod]
        public async Task ADeclinedInvitationFormsNoGroupAndTheInviterIsToldSo()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await alice.SendAsync(Join(GroupRequestType.Invited, bob));
            await bob.ExpectAsync<Dlgi2Packet>();
            var declined = alice.Mark();

            await bob.SendAsync(Join(GroupRequestType.Declined, alice));

            await alice.ExpectAsync<Sayi2Packet>(p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Message == Game18NConstString.GroupInviteRejected, "the inviter reads the refusal");
            Assert.IsFalse(alice.Since<PinitPacket>(declined).Any(GroupOf(2)), "no group is formed");

            // An answer given twice is not an invitation any more.
            var late = alice.Mark();
            await bob.SendAsync(Join(GroupRequestType.Accepted, alice));
            Assert.IsTrue(await alice.NoneSinceAsync(late, GroupOf(2), TimeSpan.FromSeconds(1)), "accepting after declining forms no group");
        }

        [TestMethod]
        public async Task AGroupCannotBeJoinedWithoutAnInvitation()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            var uninvited = alice.Mark();

            await bob.SendAsync(Join(GroupRequestType.Accepted, alice));

            Assert.IsTrue(await alice.NoneSinceAsync(uninvited, GroupOf(2), TimeSpan.FromSeconds(1)), "no group is formed");
        }

        [TestMethod]
        public async Task AGroupFormedIsShownToItsMembersAndToTheMap()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            await alice.SendAsync(Join(GroupRequestType.Invited, bob));
            await bob.ExpectAsync<Dlgi2Packet>();
            var formed = alice.Mark();
            var joined = bob.Mark();
            var seen = carol.Mark();

            await bob.SendAsync(Join(GroupRequestType.Accepted, alice));

            CollectionAssert.AreEqual(Ids(alice, bob), Members(await alice.ExpectSinceAsync(formed, GroupOf(2), "the group of two")));
            CollectionAssert.AreEqual(Ids(alice, bob), Members(await bob.ExpectSinceAsync(joined, GroupOf(2), "the group of two")));
            await alice.ExpectSinceAsync(formed, Told(Game18NConstString.YouAreGroupLeader), "the inviter told she leads");
            await bob.ExpectSinceAsync(joined, Told(Game18NConstString.JoinedParty), "the one who accepted told he joined");
            await bob.ExpectSinceAsync<SayiPacket>(joined, p => p.Message == Game18NConstString.LootInTurn, "the party's looting mode");
            var shown = await carol.ExpectSinceAsync<PidxPacket>(seen, null, "the group shown to the map");
            Assert.IsNotNull(shown.GroupId, "the group has a number");
            CollectionAssert.AreEqual(Ids(alice, bob),
                (shown.SubPackets ?? []).OfType<PidxSubPacket>().Select(member => member.VisualId).OrderBy(id => id).ToArray());
        }

        [TestMethod]
        public async Task AMembersBarsCarryThePlaceTheMemberListGivesIt()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            var formed = alice.Mark();

            // The one who invites was created last: the order of joining is not the order of the ids.
            await InviteAsync(bob, alice, 2);

            var list = await alice.ExpectSinceAsync(formed, GroupOf(2), "the group of two");
            var place = (list.PinitSubPackets ?? []).OfType<PinitSubPacket>().Single(member => member.VisualId == bob.CharacterId).GroupPosition;
            var bar = await alice.ExpectSinceAsync(formed, BarsOf(bob), "Bob's bars");
            Assert.AreEqual(2, place, "the one who invited holds the first place after a partner and a pet");
            Assert.AreEqual(place, bar.GroupOrder, "his bars are sent for the place the list gave him");
        }

        [TestMethod]
        public async Task MembersAreToldEachOthersHpWhenTheGroupForms()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116, configure: c => c.Hp = 100);
            var formed = alice.Mark();

            await InviteAsync(alice, bob, 2);

            var bar = await alice.ExpectSinceAsync(formed, BarsOf(bob), "Bob's bars");
            Assert.AreEqual(100 * 100 / MostHp, bar.HpLeft, "the part of his HP he has left");
            Assert.AreEqual(100, bar.HpLoad, "the HP he has left");
        }

        [TestMethod]
        public async Task AMembersHpChangeIsShownToTheOthers()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            var wounded = await Harness.AddPlayerAsync("Bob", x: 81, y: 116, configure: c => c.Hp = 100);
            await Harness.GiveAsync(wounded, WorldData.Potion, 1, pocket: NoscorePocketType.Main);
            await using var bob = Harness.Client(wounded);
            await bob.EnterWorldAsync(wounded.Slot);
            await InviteAsync(alice, bob, 2);
            var drunk = alice.Mark();

            await bob.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = bob.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });
            await bob.ExpectAsync<StatPacket>(p => p.Hp == 100 + WorldData.PotionHp, "the HP after the potion");

            // The bars come from a timer: one may be sent before the potion, and regeneration can add
            // to his HP before the next, so the bar is only known to reach at least the potion's share.
            var healed = (100 + WorldData.PotionHp) * 100 / MostHp;
            await alice.ExpectSinceAsync<PstPacket>(drunk, p => BarsOf(bob)(p) && p.HpLeft >= healed, $"Bob's bars at {healed}% or more");
        }

        [TestMethod]
        public async Task TheOneWhoInvitedSetsHowTheGroupLoots()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            var formed = alice.Mark();
            await InviteAsync(alice, bob, 2);
            await alice.ExpectSinceAsync(formed, Told(Game18NConstString.YouAreGroupLeader), "the inviter told she leads");
            var refused = bob.Mark();

            await bob.SendAsync(ShareTheLoot);

            await bob.ExpectSinceAsync(refused, Told(Game18NConstString.CanNotChangeGroupMode), "the member refused");
            var changed = alice.Mark();
            var heard = bob.Mark();

            await alice.SendAsync(ShareTheLoot);

            await bob.ExpectSinceAsync(heard, Announced(Game18NConstString.ShareAsGroupChanged), "the new way of looting announced to the member");
            await alice.ExpectSinceAsync(changed, Announced(Game18NConstString.ShareAsGroupChanged), "the new way of looting announced to the leader");
        }

        [TestMethod]
        public async Task TheLeaderStillLeadsAfterChangingMap()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", x: 80, y: 116, authority: AuthorityType.GameMaster);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            var formed = alice.Mark();
            await InviteAsync(alice, bob, 2);
            await alice.ExpectSinceAsync(formed, Told(Game18NConstString.YouAreGroupLeader), "the inviter told she leads");

            var moved = alice.Mark();
            await alice.SendAsync(new TeleportPacket { TeleportArgument = WorldData.Meadow.ToString(), MapX = 80, MapY = 21 });
            await alice.ExpectSinceAsync<AtPacket>(moved, p => p.MapId == WorldData.Meadow, "Alice on the meadow");
            var refused = alice.Mark();
            var changed = bob.Mark();

            await alice.SendAsync(ShareTheLoot);

            await bob.ExpectSinceAsync(changed, Announced(Game18NConstString.ShareAsGroupChanged), "the leader still sets how the group loots");
            Assert.IsFalse(alice.Since<InfoiPacket>(refused).Any(Told(Game18NConstString.CanNotChangeGroupMode)), "the leader is not refused");
        }

        [TestMethod]
        public async Task AGroupOfTwoIsDisbandedWhenOneLeaves()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            await InviteAsync(alice, bob, 2);
            var left = alice.Mark();
            var gone = bob.Mark();
            var seen = carol.Mark();

            await bob.SendAsync(new PleavePacket());

            await alice.ExpectSinceAsync(left, GroupOf(0), "Alice on her own");
            await bob.ExpectSinceAsync(gone, GroupOf(0), "Bob on his own");
            await alice.ExpectSinceAsync(left, Announced(Game18NConstString.PartyDisbanded), "the end of the group announced to Alice");
            await carol.ExpectSinceAsync(seen, Ungrouped(alice), "Alice shown without a group");
            await carol.ExpectSinceAsync(seen, Ungrouped(bob), "Bob shown without a group");
        }

        [TestMethod]
        public async Task TheEndOfAGroupIsAnnouncedOnceToTheOneLeftBehindAndNotToTheOneLeaving()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await InviteAsync(alice, bob, 2);
            var left = alice.Mark();
            var gone = bob.Mark();

            await bob.SendAsync(new PleavePacket());

            await alice.ExpectSinceAsync(left, Announced(Game18NConstString.PartyDisbanded), "the end of the group announced to Alice");
            await bob.ExpectSinceAsync(gone, GroupOf(0), "Bob on his own");
            await Task.Delay(TimeSpan.FromSeconds(1));
            Assert.AreEqual(1, alice.Since<MsgiPacket>(left).Count(Announced(Game18NConstString.PartyDisbanded)), "announcements to Alice");
            Assert.AreEqual(0, bob.Since<MsgiPacket>(gone).Count(Announced(Game18NConstString.PartyDisbanded)), "announcements to Bob");
        }

        [TestMethod]
        public async Task ANewGroupCanBeFormedAfterOneWasDisbanded()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await InviteAsync(alice, bob, 2);
            var left = alice.Mark();
            await alice.SendAsync(new PleavePacket());
            await alice.ExpectSinceAsync(left, GroupOf(0), "Alice on her own");
            await bob.ExpectAsync(GroupOf(0), "Bob on his own");

            await InviteAsync(bob, alice, 2);

            await alice.SendAsync(new GroupTalkPacket { Message = "still here" });
            StringAssert.EndsWith(await HeardAsync(bob), "still here");
        }

        [TestMethod]
        [SilentRequest(";", "an empty line says nothing")]
        public async Task ABlankGroupLineReachesNoOne()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 118);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 118);
            await InviteAsync(alice, bob, 2);
            var said = bob.Mark();

            await alice.SendAsync(new GroupTalkPacket { Message = "   " });
            await alice.SendAsync(new GroupTalkPacket { Message = "after the blank" });

            var first = await bob.ExpectSinceAsync<SpeakPacket>(said, null, "the first group line he hears");
            StringAssert.EndsWith(first.Message, "after the blank");
        }

        [TestMethod]
        public async Task InAGroupOfThreeTheOthersStayTogetherWhenOneLeaves()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            await InviteAsync(alice, bob, 2);
            await InviteAsync(bob, carol, 3);
            var stayed = alice.Mark();
            var kept = bob.Mark();
            var left = carol.Mark();

            await carol.SendAsync(new PleavePacket());

            await carol.ExpectSinceAsync(left, GroupOf(0), "Carol on her own");
            CollectionAssert.AreEqual(Ids(alice, bob), Members(await alice.ExpectSinceAsync(stayed, GroupOf(2), "the group of two")));
            CollectionAssert.AreEqual(Ids(alice, bob), Members(await bob.ExpectSinceAsync(kept, GroupOf(2), "the group of two")));
            Assert.IsFalse(alice.Since<MsgiPacket>(stayed).Any(Announced(Game18NConstString.PartyDisbanded))
                || bob.Since<MsgiPacket>(kept).Any(Announced(Game18NConstString.PartyDisbanded)),
                "the group is not disbanded");

            var said = carol.Mark();
            await alice.SendAsync(new GroupTalkPacket { Message = "two of us now" });
            StringAssert.EndsWith(await HeardAsync(bob), "two of us now");
            Assert.IsTrue(await carol.NoneSinceAsync<SpeakPacket>(said, null, TimeSpan.FromSeconds(1)),
                "the one who left hears the group no more");
        }

        [TestMethod]
        public async Task WhenTheLeaderLeavesAGroupOfThreeTheNextToHaveJoinedLeads()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            var formed = alice.Mark();
            await InviteAsync(alice, bob, 2);
            await alice.ExpectSinceAsync(formed, Told(Game18NConstString.YouAreGroupLeader), "the inviter told she leads");
            await InviteAsync(bob, carol, 3);
            var promoted = bob.Mark();
            var kept = carol.Mark();
            var left = alice.Mark();

            await alice.SendAsync(new PleavePacket());

            await alice.ExpectSinceAsync(left, GroupOf(0), "Alice on her own");
            CollectionAssert.AreEqual(Ids(bob, carol), Members(await bob.ExpectSinceAsync(promoted, GroupOf(2), "the group of two")));
            CollectionAssert.AreEqual(Ids(bob, carol), Members(await carol.ExpectSinceAsync(kept, GroupOf(2), "the group of two")));
            await bob.ExpectSinceAsync(promoted, Told(Game18NConstString.YouAreNowGroupLeader), "Bob told he leads");
            Assert.IsFalse(carol.Since<InfoiPacket>(kept).Any(Told(Game18NConstString.YouAreNowGroupLeader)), "Carol is not told she leads");
        }

        [TestMethod]
        public async Task AFourthIsRefusedByAFullGroup()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            await using var dave = await Harness.EnterAsync("Dave", x: 83, y: 116);
            await InviteAsync(alice, bob, 2);
            await bob.SendAsync(Join(GroupRequestType.Invited, dave));
            await dave.ExpectAsync(InvitedBy(bob), "the group invitation");
            await InviteAsync(carol, bob, 3);
            var refused = bob.Mark();
            var turnedAway = dave.Mark();

            await dave.SendAsync(Join(GroupRequestType.Accepted, bob));

            await dave.ExpectSinceAsync(turnedAway, Told(Game18NConstString.GroupIsFull), "the fourth turned away");
            await bob.ExpectSinceAsync(refused, Told(Game18NConstString.GroupIsFull), "the one who invited told why");
            Assert.IsFalse(dave.Since<PinitPacket>(turnedAway).Any(p => Members(p).Length > 0),
                "the fourth is in no group");

            var asked = dave.Mark();
            await dave.SendAsync(Join(GroupRequestType.Invited, alice));
            await dave.ExpectSinceAsync(asked, Told(Game18NConstString.GroupIsFull), "the fourth turned away when he asks");
            var said = dave.Mark();
            await alice.SendAsync(new GroupTalkPacket { Message = "three is enough" });
            StringAssert.EndsWith(await HeardAsync(carol), "three is enough");
            Assert.IsFalse(dave.Since<SpeakPacket>(said).Any(), "the fourth does not hear the group");
        }

        [TestMethod]
        public async Task AFullGroupInvitesNobody()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            await using var dave = await Harness.EnterAsync("Dave", x: 83, y: 116);
            await InviteAsync(alice, bob, 2);
            await InviteAsync(bob, carol, 3);
            var asking = carol.Mark();
            var left = dave.Mark();

            await carol.SendAsync(Join(GroupRequestType.Invited, dave));

            await carol.ExpectSinceAsync(asking, Told(Game18NConstString.YourGroupIsFull), "the notice that her party is full");
            Assert.IsTrue(await dave.NoneSinceAsync(left, InvitedBy(carol), TimeSpan.FromSeconds(1)), "Dave is asked nothing");
        }

        [TestMethod]
        public async Task AMemberWhoLeavesTheWorldLeavesTheGroup()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            var stayed = alice.Mark();
            await using (var bob = await Harness.EnterAsync("Bob", x: 81, y: 116))
            {
                await InviteAsync(alice, bob, 2);
                await InviteAsync(bob, carol, 3);
                stayed = alice.Mark();
            }

            CollectionAssert.AreEqual(Ids(alice, carol), Members(await alice.ExpectSinceAsync(stayed, GroupOf(2), "the group of two")));
            await alice.SendAsync(new GroupTalkPacket { Message = "he is gone" });
            StringAssert.EndsWith(await HeardAsync(carol), "he is gone");
        }

        [TestMethod]
        public async Task AGroupOfTwoEndsWhenOneLeavesTheWorld()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            int left;
            await using (var bob = await Harness.EnterAsync("Bob", x: 81, y: 116))
            {
                await InviteAsync(alice, bob, 2);
                left = alice.Mark();
            }

            await alice.ExpectSinceAsync(left, GroupOf(0), "Alice on her own");
            await alice.ExpectSinceAsync(left, Announced(Game18NConstString.PartyDisbanded), "the end of the group announced");
        }

        [TestMethod]
        public async Task AKillGivesExperienceToEveryMemberOnTheMap()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 32, 72);
            await InviteAsync(alice, bob, 2);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey, "the prey on the map");
            var killed = alice.Mark();
            var watched = bob.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            var hers = (await alice.ExpectSinceAsync<LevPacket>(killed, null, "her experience")).LevelXp;
            var his = (await bob.ExpectSinceAsync<LevPacket>(watched, null, "his experience")).LevelXp;
            Assert.IsTrue(hers > 0, "the one who killed gains experience");
            Assert.AreEqual(hers, his, "the one who only watched gains as much");
        }

        [TestMethod]
        public async Task AMemberRidingAMountThatForbidsItGainsNothingFromThePartysKill()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            var rider = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 32, 72);
            await Harness.GiveAsync(rider, WorldData.LoneSteed, 1, pocket: NoscorePocketType.Mount);
            await using var bob = Harness.Client(rider);
            await bob.EnterWorldAsync(rider.Slot);
            await bob.SendAsync(UseMount(bob, 0));
            await bob.ExpectAsync<DelayPacket>();
            await Task.Delay(TimeSpan.FromSeconds(3.2));
            await bob.SendAsync(UseMount(bob, 2));
            await bob.ExpectAsync<CondPacket>(p => p.VisualType == VisualType.Player && p.VisualId == bob.CharacterId
                && p.Speed == WorldData.SteedSpeed, "Bob on his mount");
            await InviteAsync(alice, bob, 2);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey, "the prey on the map");
            var killed = alice.Mark();
            var watched = bob.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            Assert.IsTrue((await alice.ExpectSinceAsync<LevPacket>(killed, null, "her experience")).LevelXp > 0, "the one who killed gains experience");
            Assert.IsTrue(await bob.NoneSinceAsync<LevPacket>(watched, _ => true, TimeSpan.FromSeconds(2)), "the rider gains none");
        }

        private static UseItemPacket UseMount(TestClient user, short mode) => new()
        {
            VisualType = VisualType.Player,
            VisualId = user.CharacterId,
            Type = PocketType.Mount,
            Slot = 0,
            Mode = mode,
            Parameter = 0,
        };
    }
}
