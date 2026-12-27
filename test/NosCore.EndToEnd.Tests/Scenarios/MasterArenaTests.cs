//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Event;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // A party of three registers together for the Arena of Masters, and every member spends one of
    // their entries, which come from tickets.
    [TestClass]
    public class MasterArenaTests
    {
        private const short SearchSeconds = 300;

        private static Task GiveTicketAsync(Player player) =>
            Harness.GiveAsync(player, WorldData.MasterArenaTicket, 1, pocket: NoscorePocketType.Main);

        private static async Task UseTicketAsync(TestClient client)
        {
            var used = client.Mark();
            await client.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = client.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ArenaMastersEntriesIncreased },
                await client.ExpectSinceAsync<MsgiPacket>(used, p => p.Message == Game18NConstString.ArenaMastersEntriesIncreased,
                    "the entry added"));
        }

        // A game master who opened the Arena of Masters, with two others in their party.
        private static async Task<TestClient[]> PartyInTheOpenArenaAsync(bool withEntries)
        {
            var prepare = withEntries ? GiveTicketAsync : (Func<Player, Task>?)null;
            var party = new TestClient[3];
            try
            {
                party[0] = await ArenaTests.InTheArenaAsync("Leader", AuthorityType.GameMaster, prepare: prepare);
                party[1] = await ArenaTests.InTheArenaAsync("Second", prepare: prepare);
                party[2] = await ArenaTests.InTheArenaAsync("Third", prepare: prepare);
                await party[0].SendAsync(new EventPacket { EventType = EventType.MasterArena });
                await ArenaTests.GroupAsync(party[0], party[1], party[2]);
                if (withEntries)
                {
                    foreach (var member in party)
                    {
                        await UseTicketAsync(member);
                    }
                }

                return party;
            }
            catch
            {
                await LeaveAsync(party);
                throw;
            }
        }

        private static async Task LeaveAsync(TestClient[] party)
        {
            foreach (var member in party.Where(member => member != null))
            {
                await member.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task UsingATicketAddsAnEntry()
        {
            var player = await Harness.AddPlayerAsync("Ticket");
            await GiveTicketAsync(player);
            await using var client = Harness.Client(player);
            await client.EnterWorldAsync(player.Slot);

            await UseTicketAsync(client);
        }

        [TestMethod]
        public async Task RegisteringWithoutAPartyOfThreeIsRefused()
        {
            await using var alone = await ArenaTests.InTheArenaAsync("Alone", AuthorityType.GameMaster);
            await alone.SendAsync(new EventPacket { EventType = EventType.MasterArena });
            var registering = alone.Mark();

            await ArenaTests.RegisterAsync(alone, NrunRunnerType.ArenaRegisterMaster);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.ThreeMemberInGroupRequired },
                await alone.ExpectSinceAsync<MsgiPacket>(registering, p => p.Message == Game18NConstString.ThreeMemberInGroupRequired,
                    "the refusal"));
            Assert.IsTrue(await alone.NoneSinceAsync<BSInfoPacket>(registering, null, TimeSpan.FromSeconds(1)), "the player was registered");
        }

        [TestMethod]
        public async Task APartyWithoutEntriesIsRefused()
        {
            var party = await PartyInTheOpenArenaAsync(withEntries: false);
            try
            {
                var registering = party[0].Mark();

                await ArenaTests.RegisterAsync(party[0], NrunRunnerType.ArenaRegisterMaster);

                const Game18NConstString tooFew = Game18NConstString.OneParticipantsNumberofEntriesIsTooLowForTheArenaofMasters;
                PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = tooFew },
                    await party[0].ExpectSinceAsync<MsgiPacket>(registering, p => p.Message == tooFew, "the refusal"));
                Assert.IsTrue(await party[0].NoneSinceAsync<BSInfoPacket>(registering, null, TimeSpan.FromSeconds(1)), "the party was registered");
            }
            finally
            {
                await LeaveAsync(party);
            }
        }

        [TestMethod]
        public async Task APartyOfThreeWithEntriesIsSearchedAnOpposingTeamFor()
        {
            var party = await PartyInTheOpenArenaAsync(withEntries: true);
            try
            {
                var registering = party.Select(member => member.Mark()).ToArray();

                await ArenaTests.RegisterAsync(party[0], NrunRunnerType.ArenaRegisterMaster);

                for (var i = 0; i < party.Length; i++)
                {
                    PacketAssert.AreEqual(new BSInfoPacket
                    {
                        Mode = BsInfoMode.Open,
                        Title = BscPacketType.ArenaOfMasters,
                        Time = SearchSeconds,
                        Text = BsInfoText.SearchOpposingTeam,
                    }, await party[i].ExpectSinceAsync<BSInfoPacket>(registering[i], null, "the search window"));
                }

                // The search ends for the whole party when one of them leaves the world.
                await party[0].DisposeAsync();
                foreach (var (member, mark) in party.Zip(registering).Skip(1))
                {
                    await member.ExpectSinceAsync<BSInfoPacket>(mark, p => p.Mode == BsInfoMode.Close, "the search over");
                }
            }
            finally
            {
                await LeaveAsync(party);
            }
        }
    }
}
