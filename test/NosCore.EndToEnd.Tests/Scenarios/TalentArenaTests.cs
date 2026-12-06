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
    }
}
