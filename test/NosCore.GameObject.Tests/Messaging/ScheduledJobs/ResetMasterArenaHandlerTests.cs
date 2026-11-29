//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class ResetMasterArenaHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Clock.Reset(Instant.FromUtc(2026, 12, 1, 0, 0, 30));
        }

        [TestMethod]
        public async Task ANewMonthClearsMasterPointsAndEntries()
        {
            await new Spec("A new month clears an online character's master points and entries")
                .Given(TheCharacterWasLastResetAt, Instant.FromUtc(2026, 11, 2, 12, 0))
                .And(TheCharacterHas_PointsAnd_Entries, 12, 3)
                .WhenAsync(TheResetJobRuns)
                .Then(TheCharacterShouldHave_PointsAnd_Entries, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterAlreadyResetThisMonthKeepsItsProgress()
        {
            await new Spec("A character already reset this month keeps what it earned since")
                .Given(TheCharacterWasLastResetAt, Instant.FromUtc(2026, 12, 1, 0, 0, 10))
                .And(TheCharacterHas_PointsAnd_Entries, 2, 1)
                .WhenAsync(TheResetJobRuns)
                .Then(TheCharacterShouldHave_PointsAnd_Entries, 2, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterNeverResetIsCleared()
        {
            await new Spec("A character with no reset on record is cleared")
                .Given(TheCharacterWasLastResetAt, default(Instant))
                .And(TheCharacterHas_PointsAnd_Entries, 5, 2)
                .WhenAsync(TheResetJobRuns)
                .Then(TheCharacterShouldHave_PointsAnd_Entries, 0, 0)
                .ExecuteAsync();
        }

        private void TheCharacterWasLastResetAt(Instant at) => Session.Character.CharacterDto.MasterArenaResetAt = at;

        private void TheCharacterHas_PointsAnd_Entries(int points, int entries)
        {
            Session.Character.CharacterDto.MasterPoints = points;
            Session.Character.CharacterDto.MasterTicket = entries;
        }

        private Task TheResetJobRuns() => World.Create<ResetMasterArenaHandler>().Handle(new ResetMasterArenaMessage());

        private void TheCharacterShouldHave_PointsAnd_Entries(int points, int entries)
        {
            Assert.AreEqual(points, Session.Character.CharacterDto.MasterPoints);
            Assert.AreEqual(entries, Session.Character.CharacterDto.MasterTicket);
        }
    }
}
