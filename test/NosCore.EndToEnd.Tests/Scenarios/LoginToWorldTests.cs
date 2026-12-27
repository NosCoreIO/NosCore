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
using NodaTime;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class LoginToWorldTests
    {
        [TestMethod]
        public async Task TheLoginServerHandsOverToTheWorld()
        {
            await using var client = Harness.Client(await Harness.AddPlayerAsync("Alice"));

            var reply = await client.LoginAsync();

            Assert.IsNotNull(reply.World, reply.ToString());
            Assert.AreNotEqual(0, reply.Accepted?.SessionId);
        }

        [TestMethod]
        public async Task AWrongPasswordIsRefused()
        {
            await using var client = Harness.Client(await Harness.AddPlayerAsync("Alice"), "wrong");

            var reply = await client.LoginAsync();

            Assert.IsNull(reply.World);
            PacketAssert.AreEqual(new FailcPacket { Type = LoginFailType.AccountOrPasswordWrong }, reply.Refusal);
        }

        [TestMethod]
        public async Task TheCharacterListShowsTheAccountsCharacter()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);

            await client.ConnectAsync();

            var listed = client.Received.OfType<ClistPacket>().Single();
            Assert.AreEqual(player.Slot, listed.Slot);
            Assert.AreEqual(player.Name, listed.Name);
        }

        [TestMethod]
        public async Task ACharacterEntersTheWorldWhereItWasSaved()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Town, 85, 120);
            await using var client = Harness.Client(player);

            var entry = await client.EnterWorldAsync(player.Slot);

            Assert.AreEqual(player.CharacterId, client.CharacterId);
            var at = entry.OfType<AtPacket>().Single();
            Assert.AreEqual((player.CharacterId, WorldData.Town, (short)85, (short)120), (at.CharacterId, at.MapId, at.PositionX, at.PositionY));
            Assert.IsTrue(entry.OfType<StatPacket>().Any(), "the character's HP and MP are sent");
        }

        [TestMethod]
        public async Task EnteringTheWorldSetsTheClientsClockToTheServersTime()
        {
            const int ownClock = 1;
            var before = (await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(1))).ToLocalTime().TimeOfDay;

            await using var client = await Harness.EnterAsync("Alice", channel: ownClock);

            var sent = await client.ExpectAsync<NowTimePacket>(null, "the server's clock");
            var behind = (new TimeSpan(sent.Hour, sent.Minute, sent.Second) - before + TimeSpan.FromDays(1)).TotalSeconds % 86400;
            Assert.IsTrue(behind < 30, $"the clock sent is {sent.Hour}:{sent.Minute}:{sent.Second}, the server's was {before}");
        }

        [TestMethod]
        public async Task EnteringTheWorldLeavesNoMapBeforeTheFirstCInfo()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);

            var entry = (await client.EnterWorldAsync(player.Slot)).ToList();

            var info = entry.FindIndex(p => p is CInfoPacket);
            Assert.IsFalse(entry.Take(info).Any(p => p is CMapPacket or MapOutPacket), "no map is left on entering the game");
            Assert.IsNull(entry.OfType<CInfoPacket>().First().Unknown3);
        }

        [TestMethod]
        public async Task EnteringTheWorldPinsTheNoticeBoardInsteadOfChatLines()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);

            var entry = await client.EnterWorldAsync(player.Slot);

            var board = entry.OfType<BnPacket>().ToList();
            CollectionAssert.AreEqual(new[] { "Powered by NosCore", "GitHub: https://github.com/NosCoreIO/NosCore/" },
                board.Select(p => p.Message).ToList());
            CollectionAssert.AreEqual(new byte[] { 0, 1 }, board.Select(p => p.BnNumber).ToList());
            Assert.IsFalse(entry.OfType<SayPacket>().Any(), "the notice board replaces the chat lines");
        }

        [TestMethod]
        public async Task ALoginTakesTheAccountOverFromAClientGoneWithoutClosingItsConnection()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await using var gone = Harness.Client(player);
            await gone.EnterWorldAsync(player.Slot);
            await gone.WalkAsync(81, 117);
            await Task.Delay(500);
            await using var back = Harness.Client(player);

            var entry = await back.EnterWorldAsync(player.Slot);

            Assert.IsTrue(await gone.ClosedWithinAsync(TimeSpan.FromSeconds(1)), "the session left open is closed");
            var at = entry.OfType<AtPacket>().Single();
            Assert.AreEqual(((short)81, (short)117), (at.PositionX, at.PositionY), "the closed session was saved first");
        }

        [TestMethod]
        public async Task APasswordAloneDoesNotEndTheSessionOfAnAccountWithASecondFactor()
        {
            const int ownClock = 1;
            var player = await Harness.AddPlayerAsync("Alice");
            var secret = TestMfa.CreateSecret();
            await ChangeAccountAsync(player, account => account.MfaSecret = secret);
            await using var owner = Harness.Client(player, channel: ownClock);
            await owner.OpenSessionAsync();
            await GiveCodeAsync(owner, secret, ownClock);
            await owner.EnterWorldAsync(player.Slot);
            await using var other = Harness.Client(player, channel: ownClock);

            await other.OpenSessionAsync();

            Assert.IsFalse(await owner.ClosedWithinAsync(TimeSpan.FromSeconds(1)), "the owner plays on");
            // A code counts once, so the next one is needed.
            await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(30));
            await GiveCodeAsync(other, secret, ownClock);
            Assert.IsTrue(await owner.ClosedWithinAsync(TimeSpan.FromSeconds(5)), "with the code, the new session takes over");
            await ChangeAccountAsync(player, account => account.MfaSecret = null);
        }

        [TestMethod]
        public async Task TheStoredPasswordIsReplacedByASaltedHashThatStillSignsIn()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            var before = await StoredPasswordAsync(player);
            await using var first = Harness.Client(player);
            await first.LoginAsync();

            var after = await StoredPasswordAsync(player);
            await using var again = Harness.Client(player);
            var reply = await again.LoginAsync();

            Assert.AreNotEqual(before, after);
            StringAssert.StartsWith(after, "pbkdf2-sha512$");
            Assert.IsNotNull(reply.World, reply.ToString());
        }

        private static async Task GiveCodeAsync(TestClient client, string secret, int channel)
        {
            await client.ExpectAsync<Packets.ServerPackets.UI.GuriPacket>(null, "the question for the code");
            var now = await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromMilliseconds(1));
            await client.SendAsync(new Packets.ClientPackets.UI.GuriPacket
            {
                Type = GuriPacketType.TextInputReply, Argument = 3, VisualId = 0, Data = 0, Value = TestMfa.CodeAt(secret, Instant.FromDateTimeOffset(now))
            });
            await client.ExpectAsync<ClistEndPacket>();
        }

        private static async Task ChangeAccountAsync(Player player, Action<Account> change)
        {
            await using var context = Harness.Database.CreateContext();
            change(await context.Set<Account>().SingleAsync(a => a.Name == player.Account));
            await context.SaveChangesAsync();
        }

        private static async Task<string?> StoredPasswordAsync(Player player)
        {
            await using var context = Harness.Database.CreateContext();
            return (await context.Set<Account>().AsNoTracking().SingleAsync(a => a.Name == player.Account)).Password;
        }

        [TestMethod]
        public async Task TheAccountIsNeverInTheWorldTwice()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var first = Harness.Client(player);
            await first.EnterWorldAsync(player.Slot);
            await using var second = Harness.Client(player);

            var reply = await second.LoginAsync();

            Assert.IsNotNull(reply.World, reply.ToString());
            Assert.IsTrue(await first.ClosedWithinAsync(TimeSpan.FromSeconds(1)), "the first session is closed");
        }
    }
}
