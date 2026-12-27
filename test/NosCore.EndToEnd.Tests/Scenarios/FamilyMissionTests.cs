//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FamilyMissionTests
    {

        private static Func<Msgi2Packet, bool> Unlocked(string family, short nameItemVNum) =>
            p => p is { Type: MessageType.Default, Message: Game18NConstString.FamilyUnlockAchievement, ArgumentType: 5 }
                && Equals(p.Game18NArguments[0], family) && Equals(p.Game18NArguments[1], (long)nameItemVNum);

        private static Func<FmiPacket, bool> Completed(short questId) =>
            p => (p.Entries ?? []).Any(e => e?.QuestId == questId && e.Kind == FamilyQuestKind.Achievement
                && e.State == FamilyQuestState.Completed);

        private static async Task<Dictionary<short, FamilyQuestProgress>> StoredProgressAsync(long familyId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<FamilyQuestProgress>().AsNoTracking().Where(p => p.FamilyId == familyId)
                .ToDictionaryAsync(p => p.QuestId);
        }

        private static async Task<Family> StoredFamilyAsync(long familyId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<Family>().AsNoTracking().SingleAsync(f => f.FamilyId == familyId);
        }

        private static async Task SeedProgressAsync(long familyId, short questId, int progress, int totalCompletions)
        {
            await using var context = Harness.Database.CreateContext();
            context.Add(new FamilyQuestProgress
            {
                FamilyId = familyId, QuestId = questId, Progress = progress, TotalCompletions = totalCompletions,
                ProgressedAt = SystemClock.Instance.GetCurrentInstant()
            });
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task AMembersFirstDailyMessageUnlocksAnAchievementEveryoneHearsOf()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var outsider = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var carol = await Harness.EnterAsync(outsider);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            var written = alice.Mark();

            await bob.SendAsync(new FamilyTodayPacket { Message = "first light" });

            await alice.ExpectSinceAsync(written, Unlocked(family.Name, WorldData.FirstMessageAchievementName), "the unlock told to the head");
            await bob.ExpectAsync(Unlocked(family.Name, WorldData.FirstMessageAchievementName), "the unlock told to the writer");
            await carol.ExpectAsync(Unlocked(family.Name, WorldData.FirstMessageAchievementName), "the unlock told to someone without a family");
            await alice.ExpectSinceAsync(written, Completed(WorldData.FirstMessageAchievement), "the achievement shown as done");
            Assert.AreEqual(WorldData.MessageAchievementExperience, (await StoredFamilyAsync(family.FamilyId)).FamilyExperience);
        }

        [TestMethod]
        public async Task TheNextAchievementCarriesTheCountOn()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var other = await Harness.AddPlayerAsync("Carol", x: 82, y: 116);
            var family = await Harness.AddFamilyAsync(head, member, other);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(member);
            await using var carol = await Harness.EnterAsync(other);

            await bob.SendAsync(new FamilyTodayPacket { Message = "first light" });
            await alice.ExpectAsync(Unlocked(family.Name, WorldData.FirstMessageAchievementName), "the first unlock");
            var second = alice.Mark();
            await carol.SendAsync(new FamilyTodayPacket { Message = "second light" });

            await alice.ExpectSinceAsync(second, Unlocked(family.Name, WorldData.SecondMessageAchievementName), "the second unlock");
            var progress = await StoredProgressAsync(family.FamilyId);
            Assert.AreEqual(2, progress[WorldData.SecondMessageAchievement].Progress);
            Assert.AreEqual(2 * WorldData.MessageAchievementExperience, (await StoredFamilyAsync(family.FamilyId)).FamilyExperience);
        }

        [TestMethod]
        public async Task AnAchievementAboveTheFamilysLevelWaits()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var bob = await Harness.EnterAsync(member);

            await bob.SendAsync(new FamilyTodayPacket { Message = "first light" });

            await bob.ExpectAsync(Unlocked(family.Name, WorldData.FirstMessageAchievementName), "the unlock within reach");
            Assert.IsFalse((await StoredProgressAsync(family.FamilyId)).ContainsKey(WorldData.LevelThreeMessageAchievement),
                "a level-one family makes no progress on an achievement for level three");
        }

        [TestMethod]
        public async Task AFamilyAtTheLevelUnlocksTheAchievementWaitingForIt()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var member = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            var family = await Harness.AddFamilyAsync(f => f.FamilyLevel = WorldData.MessageAchievementFamilyLevel, head, member);
            await using var bob = await Harness.EnterAsync(member);

            await bob.SendAsync(new FamilyTodayPacket { Message = "first light" });

            await bob.ExpectAsync(Unlocked(family.Name, WorldData.LevelThreeMessageAchievementName), "the unlock for level three");
            Assert.IsNotNull((await StoredProgressAsync(family.FamilyId))[WorldData.LevelThreeMessageAchievement].CompletedAt);
        }

        [TestMethod]
        public async Task AMissionsProgressIsShownOnEntering()
        {
            var head = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            var family = await Harness.AddFamilyAsync(head);
            await SeedProgressAsync(family.FamilyId, WorldData.RaidMissionId, 4, 3);
            var client = Harness.Client(head);
            await using var _ = client;

            await client.EnterWorldAsync(head.Slot);

            PacketAssert.AreEqual(new FmiPacket
            {
                Entries =
                [
                    new FmiSubPacket
                    {
                        Kind = FamilyQuestKind.Mission, QuestId = WorldData.MonthlyExperienceMission, State = FamilyQuestState.InProgress
                    },
                    new FmiSubPacket
                    {
                        Kind = FamilyQuestKind.Achievement, QuestId = WorldData.FirstMessageAchievement, State = FamilyQuestState.InProgress
                    },
                    new FmiSubPacket
                    {
                        Kind = FamilyQuestKind.Mission, QuestId = WorldData.RaidMissionId, State = FamilyQuestState.InProgress,
                        Value = 4, TotalCompletions = 3
                    }
                ]
            }, await client.ExpectSinceAsync<FmiPacket>(0, null, "the family missions"));
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyGetsNoMissions()
        {
            var loner = await Harness.AddPlayerAsync("Dave", x: 83, y: 116);
            var client = Harness.Client(loner);
            await using var _ = client;

            await client.EnterWorldAsync(loner.Slot);

            Assert.IsTrue(await client.NoneSinceAsync<FmiPacket>(0, null, TimeSpan.FromSeconds(1)), "no family, no missions");
        }
    }
}
