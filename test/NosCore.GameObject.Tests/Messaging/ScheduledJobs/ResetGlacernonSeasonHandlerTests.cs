//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class ResetGlacernonSeasonHandlerTests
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
        public async Task ANewMonthClearsContributionPointsAndBattleHistory()
        {
            await new Spec("A new month clears an online character's contribution points and battle history")
                .Given(TheCharacterWasLastResetAt, Instant.FromUtc(2026, 11, 2, 12, 0))
                .And(TheCharacterHas_Points_KillsAnd_Deaths, 12, 3, 4)
                .WhenAsync(TheResetJobRuns)
                .Then(TheCharacterShouldHave_Points_KillsAnd_Deaths, 0, 0, 0)
                .And(TheCharacterIsToldTheyWereReset)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterAlreadyResetThisMonthKeepsItsHistory()
        {
            await new Spec("A character already reset this month keeps what it earned since")
                .Given(TheCharacterWasLastResetAt, Instant.FromUtc(2026, 12, 1, 0, 0, 10))
                .And(TheCharacterHas_Points_KillsAnd_Deaths, 2, 1, 1)
                .WhenAsync(TheResetJobRuns)
                .Then(TheCharacterShouldHave_Points_KillsAnd_Deaths, 2, 1, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWithNoHistoryIsNotTold()
        {
            await new Spec("A character with nothing to clear is reset without a message")
                .Given(TheCharacterWasLastResetAt, Instant.FromUtc(2026, 11, 2, 12, 0))
                .And(TheCharacterHas_Points_KillsAnd_Deaths, 0, 0, 0)
                .WhenAsync(TheResetJobRuns)
                .Then(TheLastResetShouldBeNow)
                .And(TheCharacterIsNotTold)
                .ExecuteAsync();
        }

        private void TheCharacterWasLastResetAt(Instant at) => Session.Character.CharacterDto.Act4ResetAt = at;

        private void TheCharacterHas_Points_KillsAnd_Deaths(int points, int kills, int deaths)
        {
            Session.Character.CharacterDto.Act4Points = points;
            Session.Character.CharacterDto.Act4Kill = kills;
            Session.Character.CharacterDto.Act4Dead = deaths;
        }

        private Task TheResetJobRuns() => World.Create<ResetGlacernonSeasonHandler>().Handle(new ResetGlacernonSeasonMessage());

        private void TheCharacterShouldHave_Points_KillsAnd_Deaths(int points, int kills, int deaths)
        {
            Assert.AreEqual(points, Session.Character.CharacterDto.Act4Points);
            Assert.AreEqual(kills, Session.Character.CharacterDto.Act4Kill);
            Assert.AreEqual(deaths, Session.Character.CharacterDto.Act4Dead);
        }

        private void TheLastResetShouldBeNow() =>
            Assert.AreEqual(World.Clock.GetCurrentInstant(), Session.Character.CharacterDto.Act4ResetAt);

        private void TheCharacterIsToldTheyWereReset() => PacketAssert.AreEqual(new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.ContributionAndBattleStatsReset,
        }, Session.LastPackets.OfType<MsgiPacket>().Single());

        private void TheCharacterIsNotTold() => Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
    }
}
