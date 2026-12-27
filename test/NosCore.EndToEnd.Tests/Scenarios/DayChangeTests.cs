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
using NosCore.Data.CommandPackets;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // What a character may do once a day stays done when it signs in again, and opens again with the new day.
    [TestClass]
    public class DayChangeTests
    {
        private const int OwnClock = 1;
        private const int Midnight = 0;
        // Early enough to stay within one day, late enough for a day counted in UTC to end at another hour in the zone CI runs in.
        private const int Afternoon = 14;
        private const int FamilyDayStart = 5;
        private const int SpentSpPoints = 100;
        private const int FullSpPoints = 10_000;
        private const int LandOfLifeMinutesPerDay = 120;

        private static readonly SqstPacket NoQuestDone = SqstPacket.FromCompletedQuests(SqstPacket.BlockOf(WorldData.FishermanDailyQuest), []);

        private static async Task<int> AskAsync(TestClient client, NrunRunnerType runner, int npc)
        {
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = npc });
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == npc, "the npc's dialog");
            var asked = client.Mark();
            await client.SendAsync(new NrunPacket { Runner = runner, Type = 0, VisualType = VisualType.Npc, VisualId = npc });
            return asked;
        }

        [TestMethod]
        public async Task ADailyQuestStaysDoneUntilMidnightAndThenOpensAgainWithTheSpecialistPoints()
        {
            var afternoon = await Harness.AdvanceToAsync(OwnClock, Afternoon);
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, c =>
            {
                c.SpPoint = SpentSpPoints;
                c.SpPointsRefilledAt = afternoon;
            }, AuthorityType.GameMaster);
            await Harness.GiveQuestAsync(player, WorldData.FishermanDailyQuest);
            await using (var hunting = await Harness.EnterAsync(player, OwnClock))
            {
                var (_, cast) = await Steps.KillAsync(hunting, WorldData.Prey);
                await hunting.ExpectSinceAsync<MsgiPacket>(cast, p => p.Message == Game18NConstString.QuestComplete, "the daily quest done");
                await hunting.HandledAsync();
            }

            await using var alice = await Harness.ComeBackAsync(player, OwnClock);
            var moved = alice.Mark();
            await alice.SendAsync(new TeleportPacket
            {
                TeleportArgument = WorldData.Town.ToString(), MapX = WorldData.FishermanX, MapY = WorldData.FishermanY + 1
            });
            await alice.ExpectSinceAsync<AtPacket>(moved, p => p.MapId == WorldData.Town, "Alice beside the fisherman");
            var refused = await AskAsync(alice, NrunRunnerType.GetQuestFromRagnar, WorldData.Fisherman);
            await alice.ExpectSinceAsync<SayiPacket>(refused, p => p.Message == Game18NConstString.DailyQuestAlredyCompleted,
                "the quest still done after signing in again");
            Assert.IsFalse(alice.Received.OfType<SpPacket>().Any(p => p.SpPoint == FullSpPoints), "the points came back within the day");

            var night = alice.Mark();
            await Harness.AdvanceToAsync(OwnClock, Midnight);

            await alice.ExpectSinceAsync<SqstPacket>(night, p => p.Type == NoQuestDone.Type && p.Bitmap == NoQuestDone.Bitmap,
                "the quest no longer marked as done");
            await alice.ExpectSinceAsync<SpPacket>(night, p => p.SpPoint == FullSpPoints, "the points of the new day");
            var asked = await AskAsync(alice, NrunRunnerType.GetQuestFromRagnar, WorldData.Fisherman);
            await alice.ExpectSinceAsync<QstlistPacket>(asked,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanDailyQuest), "the daily quest handed out again");
        }

        [TestMethod]
        public async Task AnAccountCommendsAgainOnlyOnceTheDayIsOver()
        {
            await Harness.AdvanceToAsync(OwnClock, Afternoon);
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Level = 31);
            await using var bob = await Harness.EnterAsync("Bob", channel: OwnClock);
            var commend = new ComplPacket { CharacterId = bob.CharacterId };
            await using (var alice = await Harness.EnterAsync(player, OwnClock))
            {
                await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));
                await alice.SendAsync(commend);
                await alice.ExpectAsync<Sayi2Packet>(p => p.Message == Game18NConstString.HaveCommendedPercentZero, "the first commendation");
            }

            await using var back = await Harness.ComeBackAsync(player, OwnClock);
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));
            await back.SendAsync(commend);
            await back.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.CanOnlyLeadOncePerDayAndAccount, "the day's one already given");

            await Harness.AdvanceToAsync(OwnClock, Midnight);
            await back.SendAsync(commend);

            await back.ExpectAsync<Sayi2Packet>(p => p.Message == Game18NConstString.HaveCommendedPercentZero, "the next day's commendation");
        }

        [TestMethod]
        public async Task AFinishedFamilyMissionStartsAgainForEveryMemberAtFive()
        {
            var afternoon = await Harness.AdvanceToAsync(OwnClock, Afternoon);
            var head = await Harness.AddPlayerAsync("Alice");
            var member = await Harness.AddPlayerAsync("Bob");
            var late = await Harness.AddPlayerAsync("Carol");
            var family = await Harness.AddFamilyAsync(head, member, late);
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new FamilyQuestProgress
                {
                    FamilyId = family.FamilyId, QuestId = WorldData.RaidMissionId, Progress = 10, TotalCompletions = 1,
                    ProgressedAt = afternoon, CompletedAt = afternoon
                });
                await context.SaveChangesAsync();
            }

            await using var alice = await Harness.EnterAsync(head, OwnClock);
            await using var bob = await Harness.EnterAsync(member, OwnClock);
            await alice.ExpectSinceAsync<FmiPacket>(0, p => MissionIs(p, FamilyQuestState.Completed), "the mission done");
            var (aliceNight, bobNight) = (alice.Mark(), bob.Mark());
            await Harness.AdvanceToAsync(OwnClock, Midnight);
            await alice.HandledAsync();
            Assert.IsFalse(alice.Since<FmiPacket>(aliceNight).Any(), "the family's day does not end at midnight");

            await Harness.AdvanceToAsync(OwnClock, FamilyDayStart);

            await alice.ExpectSinceAsync<FmiPacket>(aliceNight, p => MissionIs(p, FamilyQuestState.InProgress), "the mission open again");
            await bob.ExpectSinceAsync<FmiPacket>(bobNight, p => MissionIs(p, FamilyQuestState.InProgress), "the mission open for the member too");
            await using var carol = await Harness.EnterAsync(late, OwnClock);
            await carol.ExpectSinceAsync<FmiPacket>(0, p => MissionIs(p, FamilyQuestState.InProgress), "the mission open for who comes later");
        }

        private static bool MissionIs(FmiPacket packet, FamilyQuestState state) =>
            (packet.Entries ?? []).Any(e => e?.QuestId == WorldData.RaidMissionId && e.State == state && (state == FamilyQuestState.Completed || e.Value == 0));

        [TestMethod]
        [DataRow(500, 20)]
        [DataRow(0, 0)]
        public async Task WhoComesBackInANewMonthSeesNothingOfLastMonthsSeasons(int pointsLeft, int kills)
        {
            var lastMonth = Instant.FromDateTimeOffset(await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.Zero)) - Duration.FromDays(40);
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.Act4Points = pointsLeft;
                c.MonthlyAct4Points = 1000;
                c.Act4Kill = kills;
                c.Act4ResetAt = lastMonth;
                c.MasterPoints = 4;
                c.MasterArenaResetAt = lastMonth;
            });

            await using (var alice = await Harness.EnterAsync(player, OwnClock))
            {
                await alice.ExpectSinceAsync<SayiPacket>(0, p => p.Message == Game18NConstString.ContributionAndBattleStatsReset, "the new season in Glacernon");
                await alice.ExpectSinceAsync<SayiPacket>(0, p => p.Message == Game18NConstString.ArenaMasterHighscoreAndEntriesReset, "the new season of the arena");
                await alice.ExpectSinceAsync<ScrPacket>(0);
                await alice.HandledAsync();
                Assert.IsTrue(alice.Received.OfType<ScrPacket>().All(p => p is { MonthlyCombatPoints: 0, CombatPointsLeft: 0, Kills: 0 }),
                    "last month's points were shown");
            }

            await using var back = await Harness.ComeBackAsync(player, OwnClock);
            Assert.IsFalse(back.Received.OfType<SayiPacket>().Any(p => p.Message is Game18NConstString.ContributionAndBattleStatsReset
                    or Game18NConstString.ArenaMasterHighscoreAndEntriesReset),
                "the season started twice");
        }

        [TestMethod]
        public async Task TheLandOfLifeStaysShutAfterItsTwoHoursUntilMidnight()
        {
            var afternoon = await Harness.AdvanceToAsync(OwnClock, Afternoon);
            var player = await Harness.AddPlayerAsync("Alice", WorldData.LandOfLife, 30, 30, c =>
            {
                c.LandOfLifeMinutes = LandOfLifeMinutesPerDay - 1;
                c.LandOfLifeResetAt = afternoon;
            });
            await Harness.AddFamilyAsync(player);
            await using (var inside = await Harness.EnterAsync(player, OwnClock))
            {
                var entered = inside.Mark();
                await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromSeconds(61));
                await inside.ExpectSinceAsync<MsgiPacket>(entered, p => p.Message == Game18NConstString.MustLeaveLandOfLife, "the time over");
                await inside.ExpectSinceAsync<CMapPacket>(entered, p => p is { IsEntering: true, Id: WorldData.Dragonveil }, "the way out");
                await inside.HandledAsync();
            }

            await using var alice = await Harness.ComeBackAsync(player, OwnClock);
            Assert.AreEqual(0L, await MinutesLeftAsync(alice), "the time spent is kept after signing in again");

            await Harness.AdvanceToAsync(OwnClock, Midnight);

            Assert.AreEqual((long)LandOfLifeMinutesPerDay, await MinutesLeftAsync(alice), "the new day's time");
        }

        private static async Task<object?> MinutesLeftAsync(TestClient client)
        {
            var asked = await AskAsync(client, NrunRunnerType.CheckLandOfLifeTime, WorldData.Enrico);
            return (await client.ExpectSinceAsync<SayiPacket>(asked, p => p.Message == Game18NConstString.RemainingLandOfLifeTime, "the time left"))
                .Game18NArguments[0];
        }
    }
}
