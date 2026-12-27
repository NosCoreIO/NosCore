//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using ClientGuri = NosCore.Packets.ClientPackets.UI.GuriPacket;
using ServerGuri = NosCore.Packets.ServerPackets.UI.GuriPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SpeechBubbleTests
    {
        // The channel whose clock the expiry scenario moves.
        private const int OwnClock = 1;
        private const int TextWindow = 4;
        private const string Text = "WTS";

        private static ClientGuri Write(string text) => new()
        {
            Type = GuriPacketType.TextInputReply, Argument = TextWindow, VisualId = 0, Data = 0, Value = text
        };

        private static async Task<TestClient> HoldingABubbleAsync(string name, int channel = 0)
        {
            var player = await Harness.AddPlayerAsync(name);
            await Harness.GiveAsync(player, WorldData.SpeechBubble, 1);
            var client = Harness.Client(player, channel: channel);
            await client.EnterWorldAsync(player.Slot);
            return client;
        }

        [TestMethod]
        public async Task UsingASpeechBubbleAsksForItsText()
        {
            await using var alice = await HoldingABubbleAsync("Alice");

            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Etc, Slot = 0, Mode = 0, Parameter = 0
            });

            PacketAssert.AreEqual(new ServerGuri { Type = GuriPacketType.TextInput, Argument = TextWindow, SecondArgument = 1, EntityId = 0 },
                await alice.ExpectAsync<ServerGuri>(p => p.Type == GuriPacketType.TextInput));
        }

        [TestMethod]
        [SilentRequest("guri", "the bag holds no bubble to write on")]
        public async Task AWrittenBubbleIsShownAndUsedUp()
        {
            await using var alice = await HoldingABubbleAsync("Alice");
            var written = alice.Mark();

            await alice.SendAsync(Write(Text));

            PacketAssert.AreEqual(new BubbleReplyPacket { Message = Text }, await alice.ExpectSinceAsync<BubbleReplyPacket>(written));
            var again = alice.Mark();
            await alice.SendAsync(Write("again"));
            Assert.IsTrue(await alice.NoneSinceAsync<BubbleReplyPacket>(again, null, TimeSpan.FromSeconds(1)), "the only bubble is used up");
        }

        [TestMethod]
        public async Task PlayersNearbySeeTheBubble()
        {
            await using var alice = await HoldingABubbleAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            await alice.SendAsync(Write(Text));
            await alice.ExpectAsync<BubbleReplyPacket>();
            var shown = bob.Mark();

            await alice.SendAsync(new ClientBubblePacket { CharacterId = alice.CharacterId, Message = Text });

            PacketAssert.AreEqual(new BubblePacket { CharacterId = alice.CharacterId, Message = Text },
                await bob.ExpectSinceAsync<BubblePacket>(shown));
        }

        [TestMethod]
        [SilentRequest("guri", "the bag holds no bubble to write on")]
        [SilentRequest("csp", "no bubble was written")]
        public async Task NoBubbleIsShownWithoutOne()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            var written = alice.Mark();

            await alice.SendAsync(Write(Text));
            await alice.SendAsync(new ClientBubblePacket { CharacterId = alice.CharacterId, Message = Text });

            Assert.IsTrue(await alice.NoneSinceAsync<BubbleReplyPacket>(written, null, TimeSpan.FromSeconds(1)), "nothing to write on");
            Assert.IsTrue(await bob.NoneSinceAsync<BubblePacket>(0, null, TimeSpan.Zero), "nothing shown");
        }

        [TestMethod]
        [SilentRequest("csp", "the bubble has ended")]
        public async Task ABubbleTheClientEndedIsNoLongerShown()
        {
            await using var alice = await HoldingABubbleAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", x: 81);
            await alice.SendAsync(Write(Text));
            await alice.ExpectAsync<BubbleReplyPacket>();
            await alice.SendAsync(new ClientBubbleEndPacket());
            var refreshed = bob.Mark();

            await alice.SendAsync(new ClientBubblePacket { CharacterId = alice.CharacterId, Message = Text });

            Assert.IsTrue(await bob.NoneSinceAsync<BubblePacket>(refreshed, null, TimeSpan.FromSeconds(1)), "the bubble was ended");
        }

        [TestMethod]
        [SilentRequest("csp", "the bubble has ended")]
        public async Task TheBubbleIsGoneOnceItsTimeIsUp()
        {
            await using var alice = await HoldingABubbleAsync("Alice", OwnClock);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, channel: OwnClock);
            await alice.SendAsync(Write(Text));
            await alice.ExpectAsync<BubbleReplyPacket>();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(WorldData.SpeechBubbleMinutes + 1));
            var refreshed = bob.Mark();

            await alice.SendAsync(new ClientBubblePacket { CharacterId = alice.CharacterId, Message = Text });

            Assert.IsTrue(await bob.NoneSinceAsync<BubblePacket>(refreshed, null, TimeSpan.FromSeconds(1)), "the bubble has expired");
        }
    }
}
