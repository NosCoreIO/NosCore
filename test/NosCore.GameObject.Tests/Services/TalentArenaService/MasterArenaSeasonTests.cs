//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.TalentArenaService;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class MasterArenaSeasonTests
    {
        private ArenaRecordComponent _character = new() { MasterPoints = 9, MasterTicket = 4 };
        private bool _reset;

        [TestMethod]
        public void TheSeasonStartsOnTheFirstOfTheMonth()
        {
            new Spec("The season starts at midnight UTC on the first of the month")
                .Then(TheSeasonOf_ShouldStartAt_, Instant.FromUtc(2026, 11, 29, 18, 0), Instant.FromUtc(2026, 11, 1, 0, 0))
                .And(TheSeasonOf_ShouldStartAt_, Instant.FromUtc(2027, 1, 1, 0, 0), Instant.FromUtc(2027, 1, 1, 0, 0))
                .Execute();
        }

        [TestMethod]
        public void TheFirstResetOfAMonthClearsEverything()
        {
            new Spec("The first reset of a month clears points and entries and records when")
                .Given(TheLastResetWasAt, Instant.FromUtc(2026, 10, 31, 23, 59))
                .When(ResettingAt, Instant.FromUtc(2026, 11, 1, 0, 1))
                .Then(AResetShouldHaveHappened, true)
                .And(TheCharacterShouldHave_PointsAnd_Entries, 0, 0)
                .And(TheLastResetShouldBe, Instant.FromUtc(2026, 11, 1, 0, 1))
                .Execute();
        }

        [TestMethod]
        public void ASecondResetInTheSameMonthDoesNothing()
        {
            new Spec("A second reset in the same month leaves points and entries alone")
                .Given(TheLastResetWasAt, Instant.FromUtc(2026, 11, 1, 0, 1))
                .When(ResettingAt, Instant.FromUtc(2026, 11, 30, 23, 59))
                .Then(AResetShouldHaveHappened, false)
                .And(TheCharacterShouldHave_PointsAnd_Entries, 9, 4)
                .Execute();
        }

        private static void TheSeasonOf_ShouldStartAt_(Instant now, Instant start) =>
            Assert.AreEqual(start, MasterArenaSeason.StartOf(now));

        private void TheLastResetWasAt(Instant at) => _character.MasterArenaResetAt = at;

        private void ResettingAt(Instant now) => _reset = MasterArenaSeason.ResetMasterArenaIfDue(ref _character, now);

        private void AResetShouldHaveHappened(bool expected) => Assert.AreEqual(expected, _reset);

        private void TheCharacterShouldHave_PointsAnd_Entries(int points, int entries)
        {
            Assert.AreEqual(points, _character.MasterPoints);
            Assert.AreEqual(entries, _character.MasterTicket);
        }

        private void TheLastResetShouldBe(Instant at) => Assert.AreEqual(at, _character.MasterArenaResetAt);
    }
}
