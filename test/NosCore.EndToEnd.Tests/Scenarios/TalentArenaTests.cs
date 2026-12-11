//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Event;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Players register alone at the arena's registrar while the Arena of Talents is open, and are then
    // searched teammates of their level for.
    [TestClass]
    public class TalentArenaTests
    {
        private const short SearchSeconds = 300;

        private static async Task<TestClient> InTheOpenArenaAsync(string name)
        {
            var client = await ArenaTests.InTheArenaAsync(name, AuthorityType.GameMaster);
            await client.SendAsync(new EventPacket { EventType = EventType.TalentArena });
            return client;
        }

        [TestMethod]
        public async Task RegisteringAloneStartsTheSearchForTeammates()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            var registering = alice.Mark();

            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);

            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Open,
                Title = BscPacketType.TalentArena,
                Time = SearchSeconds,
                Text = BsInfoText.SearchTeammates,
            }, await alice.ExpectSinceAsync<BSInfoPacket>(registering, null, "the search window"));
        }

        [TestMethod]
        public async Task CancellingTheSearchClosesItsWindow()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            var cancelling = alice.Mark();

            await alice.SendAsync(new BscPacket { Type = BscPacketType.TalentArena, Option = 0 });

            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Close,
                Title = BscPacketType.TalentArena,
                Time = 0,
                Text = BsInfoText.WaitForEntry,
            }, await alice.ExpectSinceAsync<BSInfoPacket>(cancelling, null, "the search window closed"));
        }

        [TestMethod]
        public async Task ACancelledPlayerCanRegisterAgain()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            await alice.SendAsync(new BscPacket { Type = BscPacketType.TalentArena, Option = 0 });
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Close, "the search window closed");
            var again = alice.Mark();

            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);

            await alice.ExpectSinceAsync<BSInfoPacket>(again, p => p.Mode == BsInfoMode.Open && p.Text == BsInfoText.SearchTeammates,
                "the search open again");
        }

        [TestMethod]
        public async Task APlayerInAGroupCannotRegister()
        {
            await using var bob = await InTheOpenArenaAsync("Bob");
            await using var carol = await ArenaTests.InTheArenaAsync("Carol");
            await ArenaTests.GroupAsync(bob, carol);
            var registering = carol.Mark();

            await ArenaTests.RegisterAsync(carol, NrunRunnerType.ArenaRegisterTalent);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.TeamMembersCantUseArena },
                await carol.ExpectSinceAsync<MsgiPacket>(registering, p => p.Message == Game18NConstString.TeamMembersCantUseArena,
                    "the refusal"));
            Assert.IsTrue(await carol.NoneSinceAsync<BSInfoPacket>(registering, null, TimeSpan.FromSeconds(1)), "the player was registered");
        }

        private static MsgiPacket Told(Game18NConstString message) => new() { Type = MessageType.Default, Message = message };

        [TestMethod]
        public async Task WatchingAPlayerWhoIsNotFightingIsRefused()
        {
            await using var alice = await ArenaTests.InTheArenaAsync("Alice");
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            PacketAssert.AreEqual(Told(Game18NConstString.OpponentNotInBattle),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.OpponentNotInBattle, "the refusal"));
        }

        [TestMethod]
        public async Task ARegisteredPlayerCannotWatch()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            PacketAssert.AreEqual(Told(Game18NConstString.CanNotWatchWhileRegistered),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.CanNotWatchWhileRegistered, "the refusal"));
        }

        [TestMethod]
        public async Task NobodyWatchesFromOutsideTheArena()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(asked, null, TimeSpan.FromSeconds(1)), "the request is ignored");
        }
    }
}
