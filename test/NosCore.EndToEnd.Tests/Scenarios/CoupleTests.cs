//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // A married couple carries its buff while both are in one group, wherever in the world each of them stands.
    [TestClass]
    public class CoupleTests
    {
        private const int CoupleEffect = 881;

        private static async Task MarryAsync(Player one, Player other)
        {
            await using var context = Harness.Database.CreateContext();
            foreach (var (from, to) in new[] { (one, other), (other, one) })
            {
                context.Add(new CharacterRelation
                {
                    CharacterRelationId = Guid.NewGuid(), CharacterId = from.CharacterId, RelatedCharacterId = to.CharacterId,
                    RelationType = CharacterRelationType.Spouse
                });
            }

            await context.SaveChangesAsync();
        }

        private static Func<VbPacket, bool> Couple(bool carried) =>
            packet => packet.CardId == WorldData.CoupleCard && packet.IsActivated == carried;

        private static async Task<(TestClient Alice, TestClient Bob)> CoupleApartAsync(short bobsMap)
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = bobsMap == WorldData.Town
                ? await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116)
                : await Harness.AddPlayerAsync("Bob", bobsMap, 20, 20);
            await MarryAsync(alicePlayer, bobPlayer);
            return (await Harness.EnterAsync(alicePlayer), await Harness.EnterAsync(bobPlayer));
        }

        private static async Task GroupAsync(TestClient inviter, TestClient newcomer)
        {
            await inviter.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = newcomer.CharacterId });
            await newcomer.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted }, "the group invitation");
            var joined = inviter.Mark();
            await newcomer.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = inviter.CharacterId });
            await inviter.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == 2, "the group of two");
        }

        private static UseItemPacket Separate(TestClient who) => new()
        {
            VisualType = VisualType.Player, VisualId = who.CharacterId, Type = PocketType.Etc, Slot = 0, Mode = 1, Parameter = 0
        };

        private static List<FinitSubPacket?> FriendsIn(FinitPacket finit) => finit.SubPackets ?? [];

        [TestMethod]
        public async Task ACoupleGroupedSideBySideBothCarryTheirBuff()
        {
            var (alice, bob) = await CoupleApartAsync(WorldData.Town);
            await using var _ = alice;
            await using var __ = bob;
            var aliceSeen = alice.Mark();
            var bobSeen = bob.Mark();

            await GroupAsync(alice, bob);

            await alice.ExpectSinceAsync(aliceSeen, Couple(true), "Alice's couple buff");
            await bob.ExpectSinceAsync(bobSeen, Couple(true), "Bob's couple buff");
            foreach (var spouse in new[] { alice, bob })
            {
                await alice.ExpectSinceAsync<EffectPacket>(aliceSeen, p => p.VisualEntityId == spouse.CharacterId && p.Id == CoupleEffect,
                    "the couple effect on each of them");
            }
        }

        [TestMethod]
        public async Task ACoupleGroupedOnTwoMapsBothCarryTheirBuff()
        {
            var (alice, bob) = await CoupleApartAsync(WorldData.Meadow);
            await using var _ = alice;
            await using var __ = bob;
            var aliceSeen = alice.Mark();
            var bobSeen = bob.Mark();

            await GroupAsync(alice, bob);

            await alice.ExpectSinceAsync(aliceSeen, Couple(true), "Alice's couple buff");
            await bob.ExpectSinceAsync(bobSeen, Couple(true), "Bob's couple buff");
        }

        [TestMethod]
        public async Task LeavingTheGroupTakesTheBuffFromASpouseOnAnotherMap()
        {
            var (alice, bob) = await CoupleApartAsync(WorldData.Meadow);
            await using var _ = alice;
            await using var __ = bob;
            await GroupAsync(alice, bob);
            await bob.ExpectAsync(Couple(true), "Bob's couple buff");
            var his = bob.Mark();

            await alice.SendAsync(new PleavePacket());

            await bob.ExpectSinceAsync(his, Couple(false), "Bob's couple buff gone");
        }

        [TestMethod]
        public async Task SeparatingFromASpouseOnAnotherMapTakesTheBuffFromBoth()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Meadow, 20, 20);
            await MarryAsync(alicePlayer, bobPlayer);
            await Harness.GiveAsync(alicePlayer, WorldData.SeparationLetter, 1);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            await using var bob = await Harness.EnterAsync(bobPlayer);
            await GroupAsync(alice, bob);
            await alice.ExpectAsync(Couple(true), "Alice's couple buff");
            await bob.ExpectAsync(Couple(true), "Bob's couple buff");
            var hers = alice.Mark();
            var his = bob.Mark();

            await alice.SendAsync(Separate(alice));

            await alice.ExpectSinceAsync(hers, Couple(false), "Alice's couple buff gone");
            await bob.ExpectSinceAsync(his, Couple(false), "Bob's couple buff gone");
            await bob.ExpectSinceAsync<FinitPacket>(his, p => FriendsIn(p).Count == 0, "his list without her");
        }

        [TestMethod]
        public async Task SeparatingFromASpouseOnAnotherChannelTakesHerFromHisList()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", WorldData.Town, 80, 116);
            var bobPlayer = await Harness.AddPlayerAsync("Bob", WorldData.Town, 81, 116);
            await MarryAsync(alicePlayer, bobPlayer);
            await Harness.GiveAsync(alicePlayer, WorldData.SeparationLetter, 1);
            await using var bob = await Harness.EnterAsync(bobPlayer, channel: 1);
            await using var alice = await Harness.EnterAsync(alicePlayer);
            await bob.ExpectSinceAsync<FinitPacket>(0, p => FriendsIn(p).Count == 1, "his list with her");
            var his = bob.Mark();

            await alice.SendAsync(Separate(alice));

            await bob.ExpectSinceAsync<FinitPacket>(his, p => FriendsIn(p).Count == 0, "his list without her");
        }
    }
}
