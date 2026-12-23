//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class NamedQuestButtonTests
    {
        [TestMethod]
        public async Task TheMerlingsCurseButtonHandsOutTheQuestItNames()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman });
            await alice.ExpectAsync<NpcReqPacket>(p => p.Type == VisualType.Npc && p.TargetId == WorldData.Fisherman
                && p.Data == WorldData.FishermanDialog, "the fisherman's dialog");
            var asked = alice.Mark();

            await alice.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Type = WorldData.FishermanQuest, VisualType = VisualType.Npc,
                VisualId = WorldData.Fisherman
            });

            await alice.ExpectSinceAsync<QstlistPacket>(asked,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanQuest), "the named quest in the quest window");
        }

        private static readonly NrunPacket AskForTheDailyQuest = new()
        {
            Runner = NrunRunnerType.GetQuestFromRagnar, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Fisherman
        };

        private static async Task<TestClient> TalkingToTheFishermanAsync(Player player)
        {
            var client = Harness.Client(player);
            await client.EnterWorldAsync(player.Slot);
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman });
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Fisherman, "the fisherman's dialog");
            return client;
        }

        [TestMethod]
        public async Task ADailyQuestButtonHandsOutTheNpcsQuest()
        {
            var player = await Harness.AddPlayerAsync("Bob", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await using var bob = await TalkingToTheFishermanAsync(player);
            var asked = bob.Mark();

            await bob.SendAsync(AskForTheDailyQuest);

            await bob.ExpectSinceAsync<QstlistPacket>(asked,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanDailyQuest), "the daily quest in the quest window");
        }

        [TestMethod]
        public async Task AskingAgainTheDayTheDailyQuestWasDoneIsOnlyToldSo()
        {
            var player = await Harness.AddPlayerAsync("Carol", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new CharacterQuest
                {
                    Id = Guid.NewGuid(), CharacterId = player.CharacterId, QuestId = WorldData.FishermanDailyQuest,
                    CompletedOn = SystemClock.Instance.GetCurrentInstant()
                });
                await context.SaveChangesAsync();
            }

            await using var carol = await TalkingToTheFishermanAsync(player);
            var asked = carol.Mark();

            await carol.SendAsync(AskForTheDailyQuest);

            await carol.ExpectSinceAsync<SayiPacket>(asked, p => p.VisualId == carol.CharacterId && p.Type == SayColorType.Yellow
                && p.Message == Game18NConstString.DailyQuestAlredyCompleted, "the daily quest already done");
            Assert.IsTrue(await carol.NoneSinceAsync<QstlistPacket>(asked,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanDailyQuest), TimeSpan.FromSeconds(1)),
                "the daily quest was handed out again");
        }

        [TestMethod]
        public async Task AButtonWhoseQuestIsDoneHandsOutTheNextOneOfItsChain()
        {
            var player = await Harness.AddPlayerAsync("Dave", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new CharacterQuest
                {
                    Id = Guid.NewGuid(), CharacterId = player.CharacterId, QuestId = WorldData.FishermanQuest,
                    CompletedOn = SystemClock.Instance.GetCurrentInstant()
                });
                await context.SaveChangesAsync();
            }

            await using var dave = await TalkingToTheFishermanAsync(player);
            var asked = dave.Mark();

            await dave.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Type = WorldData.FishermanQuest, VisualType = VisualType.Npc,
                VisualId = WorldData.Fisherman
            });

            await dave.ExpectSinceAsync<QstlistPacket>(asked,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanNextQuest), "the chain's next quest in the quest window");
        }
    }
}
