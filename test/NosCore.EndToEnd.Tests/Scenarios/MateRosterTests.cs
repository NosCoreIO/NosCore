//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MateRosterTests
    {
        [TestMethod]
        public async Task AskingForTheMateListListsEveryPetAndPartnerAgain()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GivePetAsync(player);
            await Harness.GivePartnerAsync(player);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var asked = alice.Mark();

            await alice.SendAsync(new NpInfoPacket { Page = 0 });

            await alice.ExpectSinceAsync<PclearPacket>(asked, null, "the list cleared");
            await alice.ExpectSinceAsync<ScpPacket>(asked, p => p.NpcMonsterVNum == WorldData.PetVNum, "the pet");
            await alice.ExpectSinceAsync<ScnPacket>(asked, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "the partner");
        }

        [TestMethod]
        public async Task TheClientsOwnListRequestGetsTheSlotsAndTheList()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GivePetAsync(player);
            await Harness.GivePartnerAsync(player);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var asked = alice.Mark();

            await alice.SendAsync(new ScpCtsPacket());

            await alice.ExpectSinceAsync<ScPStcPacket>(asked, null, "the slot counts");
            await alice.ExpectSinceAsync<PclearPacket>(asked, null, "the list cleared");
            await alice.ExpectSinceAsync<ScpPacket>(asked, p => p.NpcMonsterVNum == WorldData.PetVNum, "the pet");
            await alice.ExpectSinceAsync<ScnPacket>(asked, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "the partner");
        }
    }
}
