//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class LeavingSaveTests
    {
        private const string SaveFailed = "Save Character failed";

        private static readonly Func<QstlistPacket, bool> TheDailyQuest =
            p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanDailyQuest);

        [TestMethod]
        public async Task ASaveTheDatabaseRefusedAsThePlayerLeftIsTriedAgain()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            var failures = FailedSaves();
            Quest quest;
            await using (var alice = await Harness.EnterAsync(player))
            {
                await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman });
                await alice.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Fisherman, "the fisherman's dialog");
                await alice.SendAsync(new NrunPacket
                {
                    Runner = NrunRunnerType.GetQuestFromRagnar, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Fisherman
                });
                await alice.ExpectAsync(TheDailyQuest, "the quest in the quest window");
                // Without the quest's own row the database refuses to store that she has it.
                quest = await TakeQuestOutAsync(WorldData.FishermanDailyQuest);
            }

            try
            {
                var waited = Stopwatch.StartNew();
                while (FailedSaves() == failures)
                {
                    Assert.IsTrue(waited.Elapsed < TimeSpan.FromSeconds(10), "the save was never refused");
                    await Task.Delay(50);
                }
            }
            finally
            {
                await using var context = Harness.Database.CreateContext();
                context.Add(quest);
                await context.SaveChangesAsync();
            }

            await using var back = await Harness.ComeBackAsync(player);

            Assert.IsTrue(back.Received.OfType<QstlistPacket>().Any(TheDailyQuest), "the quest she took is still under way");
        }

        private static int FailedSaves() =>
            Harness.Stack.Lines(ServerStack.WorldServer).Count(l => l.Contains(SaveFailed, StringComparison.Ordinal));

        private static async Task<Quest> TakeQuestOutAsync(short questId)
        {
            await using var context = Harness.Database.CreateContext();
            var quest = await context.Set<Quest>().AsNoTracking().Include(q => q.QuestObjective).SingleAsync(q => q.QuestId == questId);
            await context.Set<CharacterQuest>().Where(q => q.QuestId == questId).ExecuteDeleteAsync();
            await context.Set<QuestObjective>().Where(q => q.QuestId == questId).ExecuteDeleteAsync();
            await context.Set<Quest>().Where(q => q.QuestId == questId).ExecuteDeleteAsync();
            return quest;
        }
    }
}
