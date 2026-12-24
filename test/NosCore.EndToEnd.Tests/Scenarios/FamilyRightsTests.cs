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
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.UI;
using StoredAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FamilyRightsTests
    {

        private static async Task<FamilyCharacter> StoredMembershipAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<FamilyCharacter>().AsNoTracking().SingleAsync(m => m.CharacterId == characterId);
        }

        private static async Task<Family> StoredFamilyAsync(long familyId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<Family>().AsNoTracking().SingleAsync(f => f.FamilyId == familyId);
        }

        private static async Task AppointKeeperAsync(TestClient head, Player keeper)
        {
            await head.SendAsync(new FamilyKeeperPacket { ActionWord = "Appointment", CharacterName = keeper.Name });
            await head.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.NewFamilyKeeperAppointed, "the keeper-appointed notice");
        }

        private static FAuthPacket LetKeepersInvite() => new() { MemberType = FamilyAuthority.Manager, AuthorityId = 0, Value = 1 };

        [TestMethod]
        public async Task TheHeadAppointsAKeeper()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var appointed = bob.Mark();

            await AppointKeeperAsync(alice, member);

            await bob.ExpectSinceAsync<GInfoPacket>(appointed, p => p.FamilyName == family.Name && p.CharacterFamilyAuthority == FamilyAuthority.Manager,
                "the family, for its new keeper");
            Assert.AreEqual(StoredAuthority.Manager, (await StoredMembershipAsync(member.CharacterId)).Authority);
        }

        [TestMethod]
        public async Task ADismissedKeeperIsAMemberAgain()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            await AppointKeeperAsync(alice, member);
            var dismissed = bob.Mark();

            await alice.SendAsync(new FamilyKeeperPacket { ActionWord = "Dismiss", CharacterName = member.Name });

            await alice.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.Dismissed1, "the keeper-dismissed notice");
            await bob.ExpectSinceAsync<GInfoPacket>(dismissed, p => p.CharacterFamilyAuthority == FamilyAuthority.Member, "the family, for a member");
            Assert.AreEqual(StoredAuthority.Member, (await StoredMembershipAsync(member.CharacterId)).Authority);
        }

        [TestMethod]
        public async Task ANewDeputyTakesThePlaceOfAnother()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var former = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var other = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            var next = await Harness.AddPlayerAsync("Dave", x: 83, y: 116);
            await Harness.AddFamilyAsync(head, former, other, next);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(former);
            foreach (var deputy in new[] { former, other })
            {
                var named = alice.Mark();
                await alice.SendAsync(new FamilyDeputyPacket { CharacterName = deputy.Name });
                await alice.ExpectSinceAsync<InfoiPacket>(named, p => p.Message == Game18NConstString.NewFamilyDeputyAppointed, "a new deputy");
            }

            var replaced = bob.Mark();
            await alice.SendAsync(new FamilyDeputyPacket { CharacterName = next.Name, ReplacedCharacterName = former.Name });

            await bob.ExpectSinceAsync<GInfoPacket>(replaced, p => p.CharacterFamilyAuthority == FamilyAuthority.Member, "the family, for a member");
            Assert.AreEqual(StoredAuthority.Member, (await StoredMembershipAsync(former.CharacterId)).Authority);
            Assert.AreEqual(StoredAuthority.Assistant, (await StoredMembershipAsync(other.CharacterId)).Authority);
            Assert.AreEqual(StoredAuthority.Assistant, (await StoredMembershipAsync(next.CharacterId)).Authority);
        }

        [TestMethod]
        public async Task AKeeperInvitesOnlyOnceTheHeadAllowsIt()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(f => f.ManagerCanInvite = false, head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var invited = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            await using var carol = await Harness.EnterAsync(invited);
            await AppointKeeperAsync(alice, member);

            await bob.SendAsync(new FamilyInvitePacket { CharacterName = invited.Name });
            await bob.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.NotAuthorizedToAcceptFamily, "the not-authorised notice");

            var allowed = bob.Mark();
            await alice.SendAsync(LetKeepersInvite());
            await bob.ExpectSinceAsync<GInfoPacket>(allowed, p => p.FamilyManagerCanInvit, "the family, now letting keepers invite");
            Assert.IsTrue((await StoredFamilyAsync(family.FamilyId)).ManagerCanInvite);

            await bob.SendAsync(new FamilyInvitePacket { CharacterName = invited.Name });
            var asked = await carol.ExpectAsync<Dlgi2Packet>();
            Assert.AreEqual(Game18NConstString.AskMemberFamily, asked.Question);
        }

        [TestMethod]
        public async Task OnlyTheHeadChangesTheRights()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(f => f.ManagerCanInvite = false, head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var changed = bob.Mark();

            await bob.SendAsync(LetKeepersInvite());

            Assert.IsTrue(await bob.NoneSinceAsync<GInfoPacket>(changed, p => p.FamilyManagerCanInvit, TimeSpan.FromSeconds(1)));
            Assert.IsFalse((await StoredFamilyAsync(family.FamilyId)).ManagerCanInvite);
        }

        [TestMethod]
        public async Task AKeeperShoutsOnlyOnceTheHeadAllowsIt()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var listener = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            await Harness.AddFamilyAsync(f => f.ManagerCanShout = false, head, member, listener);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            await using var carol = await Harness.EnterAsync(listener);
            await AppointKeeperAsync(alice, member);
            var refused = carol.Mark();

#pragma warning disable CS0618
            await bob.SendAsync(new FamilyShoutPacket { Message = "first call" });
            Assert.IsTrue(await carol.NoneSinceAsync<MsgPacket>(refused, p => p.Message?.EndsWith("first call", StringComparison.Ordinal) == true,
                TimeSpan.FromSeconds(1)), "a keeper may not shout yet");

            var allowed = bob.Mark();
            await alice.SendAsync(new FAuthPacket { MemberType = FamilyAuthority.Manager, AuthorityId = 2, Value = 1 });
            await bob.ExpectSinceAsync<GInfoPacket>(allowed, p => p.FamilyManagerCanShout, "the family, now letting keepers shout");

            await bob.SendAsync(new FamilyShoutPacket { Message = "second call" });
            await carol.ExpectAsync<MsgPacket>(p => p.Message?.EndsWith("second call", StringComparison.Ordinal) == true, "the keeper's shout");
#pragma warning restore CS0618
        }
    }
}
