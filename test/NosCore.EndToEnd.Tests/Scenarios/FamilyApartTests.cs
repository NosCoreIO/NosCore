//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Data.Enumerations.Character;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using JoinFamilyPacket = NosCore.Packets.ClientPackets.Families.JoinFamilyPacket;
using StoredAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Family business between a head and a member who stand on another map, or are not in the world at all.
    [TestClass]
    public class FamilyApartTests
    {
        private static Func<GInfoPacket, bool> FamilyInfo(string family, string head, int members, FamilyAuthority authority) =>
            packet => packet.FamilyName == family && packet.CharacterName == head && packet.MembersCount == members
                && packet.CharacterFamilyAuthority == authority;

        private static Func<InfoiPacket, bool> Told(Game18NConstString message) => packet => packet.Message == message;

        private static Func<GidxPacket, bool> WithoutAFamily(TestClient who) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == who.CharacterId && packet.FamilyId == null;

        private static async Task<FamilyCharacter?> StoredMembershipAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<FamilyCharacter>().AsNoTracking().SingleOrDefaultAsync(m => m.CharacterId == characterId);
        }

        [TestMethod]
        public async Task AnInvitationAcceptedOnAnotherMapAddsTheMember()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var family = await Harness.AddFamilyAsync(head);
            await using var alice = await Harness.EnterAsync(head);
            var invited = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = await Harness.EnterAsync(invited);

            await alice.SendAsync(new FamilyInvitePacket { CharacterName = invited.Name });
            await bob.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is JoinFamilyPacket, "the invitation");
            var joined = alice.Mark();
            await bob.SendAsync(new JoinFamilyPacket { Type = FamilyInviteAnswerType.Accept, CharacterId = alice.CharacterId });

            await bob.ExpectAsync(FamilyInfo(family.Name, head.Name, 2, FamilyAuthority.Member), "the family, for its new member");
            await alice.ExpectSinceAsync(joined, FamilyInfo(family.Name, head.Name, 2, FamilyAuthority.Head), "the family with two members");
            Assert.AreEqual(family.FamilyId, (await StoredMembershipAsync(invited.CharacterId))?.FamilyId);
        }

        [TestMethod]
        public async Task ABlacklistedPlayerCannotAcceptTheInvitationTheyStillHaveOpen()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await Harness.AddFamilyAsync(head);
            await using var alice = await Harness.EnterAsync(head);
            var invited = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = await Harness.EnterAsync(invited);
            await alice.SendAsync(new FamilyInvitePacket { CharacterName = invited.Name });
            await bob.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is JoinFamilyPacket, "the invitation");
            await alice.SendAsync(new BlInsPacket { CharacterId = bob.CharacterId });
            await alice.ExpectAsync(Told(Game18NConstString.CharacterBlacklisted), "Bob on her blacklist");
            var answering = bob.Mark();

            await bob.SendAsync(new JoinFamilyPacket { Type = FamilyInviteAnswerType.Accept, CharacterId = alice.CharacterId });

            Assert.IsTrue(await bob.NoneSinceAsync<GInfoPacket>(answering, null, TimeSpan.FromSeconds(1)), "Bob is not shown a family");
            Assert.IsNull(await StoredMembershipAsync(invited.CharacterId));
        }

        [TestMethod]
        public async Task AMemberOnAnotherMapIsDismissed()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var dismissed = alice.Mark();
            var told = bob.Mark();

            await alice.SendAsync(new FamilyDismissPacket { CharacterName = member.Name });

            await alice.ExpectSinceAsync(dismissed, Told(Game18NConstString.Dismissed2), "the dismissed notice");
            await alice.ExpectSinceAsync(dismissed, FamilyInfo(family.Name, head.Name, 1, FamilyAuthority.Head), "the family with one member");
            await bob.ExpectSinceAsync(told, WithoutAFamily(bob), "Bob without a family");
            Assert.IsNull(await StoredMembershipAsync(member.CharacterId));
        }

        [TestMethod]
        public async Task AMemberWhoIsAwayIsDismissedAndComesBackWithoutAFamily()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            var dismissed = alice.Mark();

            await alice.SendAsync(new FamilyDismissPacket { CharacterName = member.Name });

            await alice.ExpectSinceAsync(dismissed, Told(Game18NConstString.Dismissed2), "the dismissed notice");
            await alice.ExpectSinceAsync(dismissed, FamilyInfo(family.Name, head.Name, 1, FamilyAuthority.Head), "the family with one member");
            Assert.IsNull(await StoredMembershipAsync(member.CharacterId));
            await using var bob = await Harness.EnterAsync(member);
            Assert.IsTrue(await bob.NoneSinceAsync<GInfoPacket>(0, null, TimeSpan.FromSeconds(1)), "Bob comes back with no family");
        }

        [TestMethod]
        public async Task TheHeadHandsTheFamilyToADeputyOnAnotherMap()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);

            await alice.SendAsync(new FamilyDeputyPacket { CharacterName = member.Name });
            await alice.ExpectAsync(Told(Game18NConstString.NewFamilyDeputyAppointed), "the appointed notice");
            var handed = alice.Mark();
            var received = bob.Mark();
            await alice.SendAsync(new FamilyHeadPacket { CharacterName = member.Name });

            await alice.ExpectSinceAsync(handed, Told(Game18NConstString.FamilyHeadChanged), "the head-changed notice");
            await alice.ExpectSinceAsync(handed, FamilyInfo(family.Name, member.Name, 2, FamilyAuthority.Assistant), "the family under Bob, for Alice");
            await bob.ExpectSinceAsync(received, FamilyInfo(family.Name, member.Name, 2, FamilyAuthority.Head), "the family under Bob, for Bob");
            Assert.AreEqual(StoredAuthority.Head, (await StoredMembershipAsync(member.CharacterId))?.Authority);
        }

        [TestMethod]
        public async Task TheHeadHandsTheFamilyToADeputyOnAnotherChannel()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var bob = await Harness.EnterAsync(member, channel: 1);
            await using var alice = await Harness.EnterAsync(head);

            await alice.SendAsync(new FamilyDeputyPacket { CharacterName = member.Name });
            await alice.ExpectAsync(Told(Game18NConstString.NewFamilyDeputyAppointed), "the appointed notice");
            var handed = alice.Mark();
            var received = bob.Mark();
            await alice.SendAsync(new FamilyHeadPacket { CharacterName = member.Name });

            await alice.ExpectSinceAsync(handed, Told(Game18NConstString.FamilyHeadChanged), "the head-changed notice");
            await bob.ExpectSinceAsync(received, FamilyInfo(family.Name, member.Name, 2, FamilyAuthority.Head), "the family under Bob, on his channel");
            Assert.AreEqual(StoredAuthority.Head, (await StoredMembershipAsync(member.CharacterId))?.Authority);
        }

        [TestMethod]
        public async Task ADeletedCharacterLeavesItsFamily()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = Harness.Client(member);
            await bob.ConnectAsync();
            var deleted = alice.Mark();

            await bob.SendAsync(new CharacterDeletePacket { Slot = member.Slot, Password = WorldData.Password });

            await alice.ExpectSinceAsync(deleted, FamilyInfo(family.Name, head.Name, 1, FamilyAuthority.Head), "the family with one member");
            Assert.IsNull(await StoredMembershipAsync(member.CharacterId));
            Assert.AreEqual(CharacterState.Inactive, (await Harness.StoredAsync(member.CharacterId)).State);
        }

        [TestMethod]
        public async Task AFamilyHeadIsNotDeleted()
        {
            var head = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var member = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await Harness.AddFamilyAsync(head, member);
            await using var alice = Harness.Client(head);
            await alice.ConnectAsync();

            await alice.SendAsync(new CharacterDeletePacket { Slot = head.Slot, Password = WorldData.Password });

            await alice.ExpectAsync(Told(Game18NConstString.FamilyHeadCanNotLeave), "the head-cannot-leave notice");
            Assert.AreEqual(CharacterState.Active, (await Harness.StoredAsync(head.CharacterId)).State);
            Assert.AreEqual(StoredAuthority.Head, (await StoredMembershipAsync(head.CharacterId))?.Authority);
        }
    }
}
