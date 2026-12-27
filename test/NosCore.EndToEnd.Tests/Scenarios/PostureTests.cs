//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Movement;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class PostureTests
    {
        private static SitPacket Sit(TestClient who) => new()
        {
            Amount = 1,
            Users = [new SitSubPacket { VisualType = VisualType.Player, VisualId = who.CharacterId }]
        };

        private static Func<RestPacket, bool> Resting(TestClient who) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == who.CharacterId;

        [TestMethod]
        public async Task SittingDownAndStandingUpAreSeenByTheOthers()
        {
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            var sat = bob.Mark();

            await alice.SendAsync(Sit(alice));

            PacketAssert.AreEqual(new RestPacket { VisualType = VisualType.Player, VisualId = alice.CharacterId, IsSitting = true },
                await bob.ExpectSinceAsync(sat, Resting(alice), "Alice sitting down"));
            var stood = bob.Mark();

            await alice.SendAsync(Sit(alice));

            PacketAssert.AreEqual(new RestPacket { VisualType = VisualType.Player, VisualId = alice.CharacterId, IsSitting = false },
                await bob.ExpectSinceAsync(stood, Resting(alice), "Alice standing up"));
        }

        [TestMethod]
        public async Task SomeoneArrivingSeesASittingPlayerSitting()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            await alice.SendAsync(Sit(alice));
            await alice.ExpectAsync(Resting(alice), "Alice sitting down");

            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);

            var seen = await bob.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId, "in for Alice");
            Assert.IsTrue(seen.InCharacterSubPacket?.IsSitting, "she is shown sitting");
        }

        [TestMethod]
        [SilentRequest("rest", "the client only sits its own player and pets")]
        public async Task NobodyCanMakeAnotherPlayerSit()
        {
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            var sat = alice.Mark();

            await alice.SendAsync(Sit(bob));

            Assert.IsTrue(await alice.NoneSinceAsync(sat, Resting(bob), TimeSpan.FromSeconds(1)), "Bob stays on his feet");
        }

        [TestMethod]
        public async Task TurningIsSeenByTheOthers()
        {
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);
            var turned = bob.Mark();

            await alice.SendAsync(new ClientDirPacket { Direction = 3, VisualType = VisualType.Player, VisualId = alice.CharacterId });

            PacketAssert.AreEqual(new DirPacket { VisualType = VisualType.Player, VisualId = alice.CharacterId, Direction = 3 },
                await bob.ExpectSinceAsync<DirPacket>(turned, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId, "Alice turning"));
        }
    }
}
