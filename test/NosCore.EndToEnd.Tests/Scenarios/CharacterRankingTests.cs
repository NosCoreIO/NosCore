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
using NodaTime;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class CharacterRankingTests
    {
        private const int OwnClock = 1;

        // The master looks once a minute whether the day's rankings are missing, by the computer's own clock.
        private static readonly TimeSpan MasterCheck = TimeSpan.FromSeconds(90);

        [TestMethod]
        public async Task TheDaysRankingsReachThePlayersOnlineWhenTheMasterBuildsThem()
        {
            var ranked = await Harness.AddPlayerAsync("Star", configure: c =>
            {
                c.Compliment = short.MaxValue;
                c.MonthlyReputation = 900_000_000_000;
                c.RankingMonthAt = SystemClock.Instance.GetCurrentInstant();
            });
            var past = await Harness.AddPlayerAsync("Past", configure: c =>
            {
                c.Reput = long.MaxValue / 2;
                c.MonthlyReputation = long.MaxValue / 2;
                c.RankingMonthAt = SystemClock.Instance.GetCurrentInstant() - Duration.FromDays(32);
            });
            await using var reader = await Harness.EnterAsync("Alice", channel: OwnClock);
            await using (var context = Harness.Database.CreateContext())
            {
                await context.Set<CharacterRanking>().ExecuteDeleteAsync();
            }

            await TheRankingsAreBuiltAsync();
            var built = reader.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(1));

            var reputation = await reader.ExpectSinceAsync<FlinitPacket>(built, p => p.SubPackets?.Count > 0, "the reputation ranking");
            Assert.AreEqual(ranked.CharacterId, reputation.SubPackets?.First()?.CharacterId, "who earned the most this month leads");
            Assert.IsFalse(reputation.SubPackets?.Any(c => c?.CharacterId == past.CharacterId) ?? false, "an earlier month does not count");
            var popularity = await reader.ExpectSinceAsync<ClinitPacket>(built, p => p.SubPackets?.Count > 0, "the popularity ranking");
            Assert.AreEqual(ranked.CharacterId, popularity.SubPackets?.First()?.CharacterId, "the most commended leads");
        }

        private static async Task TheRankingsAreBuiltAsync()
        {
            var waited = Stopwatch.StartNew();
            await using var context = Harness.Database.CreateContext();
            while (!await context.Set<CharacterRanking>().AnyAsync())
            {
                Assert.IsTrue(waited.Elapsed < MasterCheck, "the master built no rankings");
                await Task.Delay(500);
            }
        }
    }
}
