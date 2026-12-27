//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class PartyLocationTests
    {
        // One player may send a group invitation only every five seconds, so a third member is invited by the second.
        private static async Task GroupAsync(TestClient inviter, TestClient newcomer, int size)
        {
            await inviter.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = newcomer.CharacterId });
            await newcomer.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted }, "the group invitation");
            var joined = inviter.Mark();
            await newcomer.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = inviter.CharacterId });
            await inviter.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == size, $"the group of {size}");
        }

        private static Func<Sayi2Packet, bool> Located(string name) =>
            packet => packet.Message == Game18NConstString.MapNo && Equals(packet.Game18NArguments[0], name);

        [TestMethod]
        public async Task AMemberIsToldWhichMapEachOtherMemberIsOn()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 89, 116);
            await using var bob = await Harness.EnterAsync(bobPlayer);
            var carolPlayer = await Harness.AddPlayerAsync("Carol", WorldData.Town, 82, 116);
            await using var carol = await Harness.EnterAsync(carolPlayer);
            await GroupAsync(alice, bob, 2);
            await GroupAsync(bob, carol, 3);
            await Task.Delay(TimeSpan.FromSeconds(4.2));
            await bob.WalkAsync(90, 116);
            await bob.SendAsync(new PreqPacket());
            await bob.ExpectAsync<AtPacket>(p => p.MapId == WorldData.Meadow, "Bob through the portal to the meadow");
            var asked = alice.Mark();

            await alice.SendAsync(new PartyLocationPacket());

            var bobs = await alice.ExpectSinceAsync(asked, Located(bobPlayer.Name), "where Bob is");
            Assert.AreEqual(((short)3, $"{WorldData.Meadow}"), (bobs.ArgumentType, $"{bobs.Game18NArguments[1]}"));
            var carols = await alice.ExpectSinceAsync(asked, Located(carolPlayer.Name), "where Carol is");
            Assert.AreEqual($"{WorldData.Town}", $"{carols.Game18NArguments[1]}");
            Assert.IsFalse(alice.Since<Sayi2Packet>(asked).Any(Located(alicePlayer.Name)), "she is not told where she is herself");
        }

        [TestMethod]
        public async Task LeavingAPartyOfTwoDisbandsItForAMemberOnAnotherMap()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = await Harness.EnterAsync(bobPlayer);
            await GroupAsync(alice, bob, 2);
            var heard = bob.Mark();

            await alice.SendAsync(new PleavePacket());

            await bob.ExpectSinceAsync<MsgiPacket>(heard, p => p.Message == Game18NConstString.PartyDisbanded, "Bob told the party is gone");
        }

        [TestMethod]
        public async Task ALonePlayerOnAnotherMapJoinsThePartyTheirInviteeIsIn()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await using var bob = await Harness.EnterAsync(bobPlayer);
            var carolPlayer = await Harness.AddPlayerAsync("Carol", WorldData.Meadow, 21, 20);
            await using var carol = await Harness.EnterAsync(carolPlayer);
            await GroupAsync(bob, carol, 2);
            var joined = alice.Mark();

            await alice.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = bob.CharacterId });
            await bob.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted }, "Alice's invitation");
            await bob.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = alice.CharacterId });

            await alice.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == 3, "Alice in the party of three");
        }

        [TestMethod]
        public async Task APartyFormedAcrossTwoMapsIsShownOnBoth()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Town, 80, 116);
            await using var nearAlice = await Harness.EnterAsync("Carol", WorldData.Town, 81, 116);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 20, 20);
            await using var nearBob = await Harness.EnterAsync("Dave", WorldData.Meadow, 21, 20);
            var seen = nearAlice.Mark();
            var seenElsewhere = nearBob.Mark();
            bool ShowsTheParty(PidxPacket packet) => packet.GroupId != null && packet.SubPackets?.Select(member => member?.VisualId)
                .SequenceEqual([alice.CharacterId, bob.CharacterId]) == true;

            await GroupAsync(alice, bob, 2);

            await nearAlice.ExpectSinceAsync<PidxPacket>(seen, ShowsTheParty, "the party shown beside the one who invited");
            await nearBob.ExpectSinceAsync<PidxPacket>(seenElsewhere, ShowsTheParty, "the party shown beside the one invited");
        }

        [TestMethod]
        public async Task ANamedMemberIsTheOnlyOneLocated()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await using var bob = await Harness.EnterAsync(bobPlayer);
            var carolPlayer = await Harness.AddPlayerAsync("Carol", WorldData.Town, 82, 116);
            await using var carol = await Harness.EnterAsync(carolPlayer);
            await GroupAsync(alice, bob, 2);
            await GroupAsync(bob, carol, 3);
            var asked = alice.Mark();

            await alice.SendAsync(new PartyLocationPacket { CharacterName = bobPlayer.Name });

            await alice.ExpectSinceAsync(asked, Located(bobPlayer.Name), "where Bob is");
            Assert.IsTrue(await alice.NoneSinceAsync(asked, Located(carolPlayer.Name), TimeSpan.FromSeconds(1)), "Carol was not asked about");
        }

        [TestMethod]
        public async Task SomeoneOutsideAGroupIsToldSo()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            await using var alice = await Harness.EnterAsync(alicePlayer);

            await alice.SendAsync(new PartyLocationPacket());

            await alice.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.NotInGroup, "the not-in-a-group notice");
        }
    }
}
