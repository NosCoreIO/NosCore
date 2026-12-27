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
using NosCore.Core.Time;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FamilyRankingTests
    {
        private static async Task<FrankStcPacket> AskAsync(TestClient client, FamilyRankingType type)
        {
            var asked = client.Mark();
            await client.SendAsync(new FrankCtsPacket { Type = type });
            return await client.ExpectSinceAsync<FrankStcPacket>(asked, null, "the ranking");
        }

        private static FrankStcSubPacket Entry(FrankStcPacket ranking, FoundedFamily family) =>
            ranking.Entries?.SingleOrDefault(e => e?.FamilyName == family.Name)
            ?? throw new AssertFailedException($"{family.Name} is not in the ranking");

        [TestMethod]
        public async Task FamiliesAreRankedByLevelThenExperience()
        {
            var leader = await Harness.AddFamilyAsync(f => (f.FamilyLevel, f.FamilyExperience) = (20, 2_000_000_000),
                await Harness.AddPlayerAsync("Alice"));
            var runnerUp = await Harness.AddFamilyAsync(f => (f.FamilyLevel, f.FamilyExperience) = (20, 1_900_000_000),
                await Harness.AddPlayerAsync("Bob"));
            await using var carol = await Harness.EnterAsync("Carol");

            var ranking = await AskAsync(carol, FamilyRankingType.DailyExperience);

            Assert.AreEqual(FamilyRankingTab.More, ranking.Type);
            PacketAssert.AreEqual(new FrankStcSubPacket { Rank = 1, FamilyName = leader.Name, FamilyLevel = 20, Value = 2_000_000_000 },
                Entry(ranking, leader));
            PacketAssert.AreEqual(new FrankStcSubPacket { Rank = 2, FamilyName = runnerUp.Name, FamilyLevel = 20, Value = 1_900_000_000 },
                Entry(ranking, runnerUp));
        }

        [TestMethod]
        public async Task TheRunningMonthRanksFamiliesByWhatTheyEarnedInIt()
        {
            var now = Instant.FromDateTimeOffset(await Harness.Stack.AdvanceClockAsync(1, TimeSpan.Zero));
            var earner = await Harness.AddFamilyAsync(
                f => (f.FamilyLevel, f.MonthlyExperience, f.RankingMonthAt) = (2, 1_500_000_000, now), await Harness.AddPlayerAsync("Alice"));
            var idle = await Harness.AddFamilyAsync(f => (f.FamilyLevel, f.FamilyExperience) = (20, 1_800_000_000),
                await Harness.AddPlayerAsync("Bob"));
            await using var carol = await Harness.EnterAsync("Carol");

            var ranking = await AskAsync(carol, FamilyRankingType.CurrentExperience);

            Assert.AreEqual(FamilyRankingTab.Current, ranking.Type);
            PacketAssert.AreEqual(new FrankStcSubPacket { Rank = 1, FamilyName = earner.Name, FamilyLevel = 2, Value = 1_500_000_000 },
                Entry(ranking, earner));
            Assert.IsFalse(ranking.Entries?.Any(e => e?.FamilyName == idle.Name) ?? false);
        }

        // The master looks once a minute whether the month is over, by the computer's own clock.
        private static readonly TimeSpan MasterCheck = TimeSpan.FromSeconds(90);

        // A month stays open this long after it ends.
        private static readonly Duration LateReports = Duration.FromMinutes(5);

        [TestMethod]
        public async Task TheFirstFamilyOfTheMonthThatEndedCompletesItsMission()
        {
            var now = SystemClock.Instance.GetCurrentInstant();
            var monthStart = ServerCalendar.Local.StartOfMonth(now, new LocalTime(5, 0));
            var lastMonth = monthStart - Duration.FromDays(1);
            var closes = monthStart + LateReports;
            var wait = MasterCheck + (closes > now ? (closes - now).ToTimeSpan() : TimeSpan.Zero);
            var head = await Harness.AddPlayerAsync("Alice");
            var second = await Harness.AddPlayerAsync("Bob");
            // Closed for now, so that the master does not name the winner before the players are listening.
            var winner = await Harness.AddFamilyAsync(f =>
                (f.FamilyLevel, f.MonthlyExperience, f.RankingMonthAt, f.RankingClosedAt) = (5, 1_000_000, lastMonth, now), head);
            var runnerUp = await Harness.AddFamilyAsync(f =>
                (f.FamilyLevel, f.MonthlyExperience, f.RankingMonthAt, f.RankingClosedAt) = (5, 900_000, lastMonth, now), second);
            await using var alice = await Harness.EnterAsync(head);
            await using var bob = await Harness.EnterAsync(second);
            var (won, lost) = (alice.Mark(), bob.Mark());

            await using (var context = Harness.Database.CreateContext())
            {
                await context.Set<Family>().ExecuteUpdateAsync(s => s.SetProperty(f => f.RankingClosedAt, lastMonth));
            }

            await alice.ExpectSinceAsync<FmiPacket>(won, p => p.Entries?.Any(e => e is
            {
                QuestId: WorldData.MonthlyExperienceMission, State: FamilyQuestState.Completed, TotalCompletions: 1
            }) == true, "the monthly mission completed", wait);
            await alice.ExpectSinceAsync<FhisStcPacket>(won, null, "the win in the family's history");
            Assert.IsFalse(bob.Since<FmiPacket>(lost).Any(), "the second family wins nothing");
            var ranking = await AskAsync(alice, FamilyRankingType.LastMonthExperience);
            Assert.AreEqual((1, 1_000_000L), (Entry(ranking, winner).Rank, Entry(ranking, winner).Value));
            Assert.AreEqual((2, 900_000L), (Entry(ranking, runnerUp).Rank, Entry(ranking, runnerUp).Value));
            await using var after = Harness.Database.CreateContext();
            Assert.AreEqual(1, (await after.Set<Family>().AsNoTracking().SingleAsync(f => f.FamilyId == winner.FamilyId)).ExperienceLeadMonths,
                "the winner starts the new month held back");
        }

        [TestMethod]
        public async Task TheDailyReputationRankingAddsUpTheMembersReputation()
        {
            var head = await Harness.AddPlayerAsync("Alice", configure: c => c.Reput = 600_000_000_000);
            var member = await Harness.AddPlayerAsync("Bob", configure: c => c.Reput = 500_000_000_000);
            var family = await Harness.AddFamilyAsync(head, member);
            await using var carol = await Harness.EnterAsync("Carol");

            var ranking = await AskAsync(carol, FamilyRankingType.DailyReputation);

            Assert.AreEqual(FamilyRankingTab.More, ranking.Type);
            var entry = Entry(ranking, family);
            Assert.AreEqual((1, 1_100_000_000_000L), (entry.Rank, entry.Value));
        }

        [TestMethod]
        public async Task AMonthWithoutFactionPointsComesBackEmpty()
        {
            await using var carol = await Harness.EnterAsync("Carol");

            var ranking = await AskAsync(carol, FamilyRankingType.CurrentAngels);

            Assert.AreEqual(FamilyRankingTab.Current, ranking.Type);
            Assert.AreEqual(0, ranking.Entries?.Count ?? 0);
        }
    }
}
