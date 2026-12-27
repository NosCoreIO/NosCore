//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NosCore.Database.Tests
{
    [TestClass]
    public class DatabaseReadinessTests
    {
        [TestMethod]
        public void ADatabaseWithEveryMigrationHasNothingToSay()
        {
            Assert.IsNull(DatabaseReadiness.Describe(176, []));
        }

        [TestMethod]
        public void OneMissingMigrationIsNamed()
        {
            Assert.AreEqual(
                "The database is 1 migration behind this build (next: 20261113061457_AddSpeedBoostDash). " +
                "Run the parser to update it, then start the server again.",
                DatabaseReadiness.Describe(175, ["20261113061457_AddSpeedBoostDash"]));
        }

        [TestMethod]
        public void SeveralMissingMigrationsAreCountedAndTheFirstIsNamed()
        {
            Assert.AreEqual(
                "The database is 2 migrations behind this build (next: First). " +
                "Run the parser to update it, then start the server again.",
                DatabaseReadiness.Describe(174, ["First", "Second"]));
        }

        [TestMethod]
        public void ADatabaseTheParserNeverFilledIsNotCalledOld()
        {
            Assert.AreEqual(
                "The database has not been filled yet. Run the parser to create it, then start the server again.",
                DatabaseReadiness.Describe(0, ["First", "Second"]));
        }

        [TestMethod]
        public void AServerThatDoesNotAnswerIsNotBlamedOnTheParser()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>()
                .UseNosCoreDatabase("Host=127.0.0.1;Port=1;Database=noscore;Username=postgres;Password=password;Timeout=2").Options;
            using var context = new NosCoreContext(options);

            var refusal = Assert.ThrowsExactly<DatabaseNotReadyException>(() => DatabaseReadiness.EnsureReachable(context.Database));

            StringAssert.StartsWith(refusal.Message, "PostgreSQL cannot be used (");
            StringAssert.Contains(refusal.Message, "DB_HOST, DB_USER and DB_PASSWORD");
        }
    }
}
