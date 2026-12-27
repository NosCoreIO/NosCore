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
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Parcel;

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
            var deleted = reader.Mark();
            await using (var context = Harness.Database.CreateContext())
            {
                await context.Set<CharacterRanking>().ExecuteDeleteAsync();
            }

            await TheRankingsAreBuiltAsync();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(1));

            var reputation = await reader.ExpectSinceAsync<FlinitPacket>(deleted,
                p => p.SubPackets?.FirstOrDefault()?.CharacterId == ranked.CharacterId, "the ranking led by who earned the most this month");
            Assert.IsFalse(reputation.SubPackets?.Any(c => c?.CharacterId == past.CharacterId) ?? false, "an earlier month does not count");
            await reader.ExpectSinceAsync<ClinitPacket>(deleted,
                p => p.SubPackets?.FirstOrDefault()?.CharacterId == ranked.CharacterId, "the ranking led by the most commended");
        }

        [TestMethod]
        public async Task ThePrizesOfTheMonthThatEndedArriveAsAParcel()
        {
            // The ranking month starts at 5 AM on the first.
            var today = (SystemClock.Instance.GetCurrentInstant() - Duration.FromHours(5)).InUtc().Date;
            var lastMonth = today.With(DateAdjusters.StartOfMonth).PlusDays(-1).AtMidnight().InUtc().ToInstant();
            await using var winner = await Harness.EnterAsync(await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.MonthlyReputation = 900_000;
                c.RankingMonthAt = lastMonth;
            }));
            await using (var context = Harness.Database.CreateContext())
            {
                await context.Set<CharacterRanking>().Where(r => r.ClosesMonth)
                    .ExecuteUpdateAsync(r => r.SetProperty(x => x.BuiltAt, lastMonth));
            }

            var parcel = await winner.ExpectAsync<ParcelPacket>(p => p.Type == ParcelPacketType.Listed, "the prize", MasterCheck);

            Assert.AreEqual((WorldData.ReputationRankingBox, (short)1),
                (parcel.ParcelAttachment?.AttachmentVNum, parcel.ParcelAttachment?.AttachmentAmount));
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
