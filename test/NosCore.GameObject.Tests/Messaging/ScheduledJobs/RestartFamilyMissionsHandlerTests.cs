//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class RestartFamilyMissionsHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task ADoneMissionStartsAgainForTheMembersOnlineAtFive()
        {
            await new Spec("Members online at five in the morning see yesterday's finished mission start again, once")
                .Given(TheMissionWasDoneAt, ServerTime.At(2026, 12, 2, 1, 0))
                .And(ItIs, ServerTime.At(2026, 12, 2, 5, 0, 30))
                .WhenAsync(TheJobRuns)
                .AndAsync(TheJobRuns)
                .Then(TheClientShouldOnceSeeTheMissionNotStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADoneMissionStaysDoneAtMidnight()
        {
            await new Spec("A finished mission stays finished across midnight")
                .Given(TheMissionWasDoneAt, ServerTime.At(2026, 12, 1, 23, 0))
                .And(ItIs, ServerTime.At(2026, 12, 2, 0, 0, 30))
                .WhenAsync(TheJobRuns)
                .Then(NothingIsSent)
                .ExecuteAsync();
        }

        private void TheMissionWasDoneAt(Instant at) => Session.Character.Family = new Family
        {
            Name = "Family",
            Quests =
            [
                new FamilyQuestStatus(new FamilyQuestDto { QuestId = 9017, Kind = FamilyQuestKind.Mission, Target = 10, ResetsDaily = true },
                    new FamilyQuestProgressDto { QuestId = 9017, Progress = 10, CompletedAt = at, ProgressedAt = at, TotalCompletions = 3 })
            ]
        };

        private void ItIs(Instant now)
        {
            World.Clock.Reset(now);
            Session.LastPackets.Clear();
        }

        private Task TheJobRuns() => World.Create<RestartFamilyMissionsHandler>().Handle(new RestartFamilyMissionsMessage());

        private void TheClientShouldOnceSeeTheMissionNotStarted()
        {
            var mission = Session.LastPackets.OfType<FmiPacket>().Single().Entries?.Single();
            Assert.AreEqual(FamilyQuestState.InProgress, mission?.State);
            Assert.AreEqual(0, mission?.Value);
            Assert.AreEqual(3, mission?.TotalCompletions);
        }

        private void NothingIsSent() => Assert.AreEqual(0, Session.LastPackets.OfType<FmiPacket>().Count());
    }
}
