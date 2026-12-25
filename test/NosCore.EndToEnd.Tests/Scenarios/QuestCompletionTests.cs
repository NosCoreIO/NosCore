//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class QuestCompletionTests
    {
        [TestMethod]
        public async Task KillingTheQuarryCompletesTheHuntQuestAndItStaysDone()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71);
            await Harness.GiveQuestAsync(player, WorldData.PreyQuest);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey
                    && p.VNum == WorldData.PreyVNum.ToString(CultureInfo.InvariantCulture), "the prey on the map");

                var (_, cast) = await Steps.KillAsync(alice, WorldData.Prey);

                await alice.ExpectSinceAsync<MsgiPacket>(cast, p => p.Message == Game18NConstString.QuestComplete, "the quest complete",
                    TimeSpan.FromSeconds(10));
                await alice.ExpectSinceAsync<QstiPacket>(cast, p => p.QuestSubPacket.QuestId == WorldData.PreyQuest, "the quest window updated");
            }

            await using var back = await Harness.ComeBackAsync(player);
            await using var context = Harness.Database.CreateContext();
            var held = await context.Set<CharacterQuest>().AsNoTracking()
                .Where(q => q.CharacterId == player.CharacterId && q.QuestId == WorldData.PreyQuest)
                .ToListAsync();
            Assert.AreEqual(1, held.Count);
            Assert.IsNotNull(held.Single().CompletedOn, "the quest is kept as done");
        }

        [TestMethod]
        public async Task ShowingAnNpcTheItemsItNeedsCompletesTheQuestAndTakesNothing()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await Harness.GiveAsync(player, WorldData.Seed, WorldData.FishermanNeededSeeds);
            await Harness.GiveQuestAsync(player, WorldData.FishermanNeededQuest);
            await using var alice = await Harness.EnterAsync(player);
            var talked = alice.Mark();

            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman });

            await alice.ExpectSinceAsync<MsgiPacket>(talked, p => p.Message == Game18NConstString.QuestComplete, "the quest complete");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(talked, null, TimeSpan.FromSeconds(1)), "the seeds were taken");
        }

        [TestMethod]
        public async Task ATalkQuestHandedOutByAHandInWaitsForItsOwnTalk()
        {
            var player = await Harness.AddPlayerAsync("Bob", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await Harness.GiveAsync(player, WorldData.Seed, 1);
            await Harness.GiveQuestAsync(player, WorldData.FishermanHandInQuest);
            await using var bob = await Harness.EnterAsync(player);
            var talk = new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman };
            var handedIn = bob.Mark();

            await bob.SendAsync(talk);

            await bob.ExpectSinceAsync<QstlistPacket>(handedIn,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanTalkQuest), "the talk quest in the quest window");
            Assert.IsTrue(await bob.NoneSinceAsync<QstiPacket>(handedIn,
                p => p.QuestSubPacket?.QuestId == WorldData.FishermanTalkQuest, TimeSpan.FromSeconds(1)), "one talk ended both quests");
            var talked = bob.Mark();

            await bob.SendAsync(talk);

            await bob.ExpectSinceAsync<QstiPacket>(talked,
                p => p.QuestSubPacket?.QuestId == WorldData.FishermanTalkQuest, "the talk quest ended by its own talk");
        }
    }
}
