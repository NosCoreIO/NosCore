//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using StoredRank = NosCore.Data.Enumerations.Family.FamilyMemberRank;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FamilyRankTests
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

        // A list pushed by an earlier change can still be on its way, so the one wanted is waited for.
        private static async Task ListsAsync(TestClient client, long characterId, FamilyMemberRank rank)
        {
            var asked = client.Mark();
            await client.SendAsync(new GListPacket { Type = GListPacketType.MemberList });
            await client.ExpectSinceAsync<GmbrPacket>(asked,
                p => (p.Members ?? []).OfType<GmbrSubPacket>().Any(m => m.CharacterId == characterId && m.Rank == rank), $"the member list showing {rank}");
        }

        [TestMethod]
        public async Task TheHeadGivesAMemberATitleThatTheListShowsAndKeeps()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);

            await alice.SendAsync(new FamilyTitlePacket { CharacterName = member.Name, Rank = FamilyMemberRank.Uncle });

            await ListsAsync(alice, member.CharacterId, FamilyMemberRank.Uncle);
            Assert.AreEqual(StoredRank.Uncle, (await StoredMembershipAsync(member.CharacterId)).Rank);
        }

        [TestMethod]
        public async Task AMemberOfANeutralFamilyKeepsTheirOwnSideWhenPromoted()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116, configure: c => c.Faction = FactionType.Demon);
            await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var promoted = bob.Mark();

            await alice.SendAsync(new FamilyManagementPacket { FamilyAuthorityType = FamilyAuthority.Manager, TargetId = member.CharacterId });

            await bob.ExpectSinceAsync<GInfoPacket>(promoted, p => p.CharacterFamilyAuthority == FamilyAuthority.Manager, "his new rank");
            Assert.IsTrue(await bob.NoneSinceAsync<FsPacket>(promoted, null, TimeSpan.FromSeconds(1)), "his side is left alone");
        }

        [TestMethod]
        public async Task AMemberCannotGiveTitles()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var other = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            await Harness.AddFamilyAsync(head, member, other);
            await using var bob = await Harness.EnterAsync(member);

            await bob.SendAsync(new FamilyTitlePacket { CharacterName = other.Name, Rank = FamilyMemberRank.Aunt });

            await ListsAsync(bob, other.CharacterId, FamilyMemberRank.Nothing);
            Assert.AreEqual(StoredRank.Nothing, (await StoredMembershipAsync(other.CharacterId)).Rank);
        }

        [TestMethod]
        public async Task ATitleForSomeoneOutsideTheFamilyIsNotFound()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var stranger = await Harness.AddPlayerAsync("Dave", x: 83, y: 116);
            await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);

            await alice.SendAsync(new FamilyTitlePacket { CharacterName = stranger.Name, Rank = FamilyMemberRank.Brother });

            await alice.ExpectAsync<Infoi2Packet>(p => p.Message == Game18NConstString.CanNotFind && Equals(p.Game18NArguments[0], stranger.Name),
                "the cannot-find notice naming him");
        }

        [TestMethod]
        public async Task ChangingTheHeadsGenderClearsEveryTitle()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var alice = await Harness.EnterAsync(head);
            await alice.SendAsync(new FamilyTitlePacket { CharacterName = member.Name, Rank = FamilyMemberRank.Father });
            await ListsAsync(alice, member.CharacterId, FamilyMemberRank.Father);

            await alice.SendAsync(new FamilyGenderPacket { Gender = GenderType.Male });

            await ListsAsync(alice, member.CharacterId, FamilyMemberRank.Nothing);
            Assert.AreEqual(StoredRank.Nothing, (await StoredMembershipAsync(member.CharacterId)).Rank);
            Assert.AreEqual(GenderType.Male, (await StoredFamilyAsync(family.FamilyId)).FamilyHeadGender);
        }

        [TestMethod]
        public async Task AMemberCannotChangeTheHeadsGender()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(f => f.FamilyHeadGender = GenderType.Female, head, member);
            await using var bob = await Harness.EnterAsync(member);

            await bob.SendAsync(new FamilyGenderPacket { Gender = GenderType.Male });
            await ListsAsync(bob, member.CharacterId, FamilyMemberRank.Nothing);

            Assert.AreEqual(GenderType.Female, (await StoredFamilyAsync(family.FamilyId)).FamilyHeadGender);
        }

        [TestMethod]
        public async Task AMemberWritesOneDailyMessageADay()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            await Harness.AddFamilyAsync(head, member);
            await using var bob = await Harness.EnterAsync(member);

            await bob.SendAsync(new FamilyTodayPacket { Message = "fished all morning" });
            await bob.SendAsync(new FamilyTodayPacket { Message = "and all afternoon" });

            await bob.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.QuotePublished, "the once-a-day notice");
            Assert.AreEqual("fished all morning", (await StoredMembershipAsync(member.CharacterId)).DailyMessage);
        }

        [TestMethod]
        public async Task TheDailyMessageWindowOpensForAMemberOnly()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.AddFamilyAsync(head);
            await using var alice = await Harness.EnterAsync(head);
            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
            var opened = carol.Mark();

            await alice.SendAsync(new TodayPacket());
            await carol.SendAsync(new TodayPacket());

            await alice.ExpectAsync<TodayStcPacket>();
            Assert.IsTrue(await carol.NoneSinceAsync<TodayStcPacket>(opened, null, TimeSpan.FromSeconds(1)), "someone without a family gets no window");
        }
    }
}
