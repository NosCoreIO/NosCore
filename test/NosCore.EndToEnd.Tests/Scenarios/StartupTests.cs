//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class StartupTests
    {
        [TestMethod]
        public async Task TheServersStartWithoutAWarning()
        {
            var warnings = Harness.Stack.StartupLines.Where(line => ProblemLevels.Any(level => line.Contains(level, StringComparison.Ordinal)));

            Assert.AreEqual("", string.Join(Environment.NewLine, warnings));
            await Task.CompletedTask;
        }

        // It runs without the game servers, and may be the first ASP.NET program its machine ever ran.
        [TestMethod]
        public async Task TheWebApiStartsWithoutAWarning()
        {
            _ = Harness.Stack;
            await using var database = await TestDatabase.TryCreateAsync()
                ?? throw new InvalidOperationException("PostgreSQL stopped answering.");
            var home = Directory.CreateTempSubdirectory("noscore-e2e-home-");

            try
            {
                var written = await ServerStack.StartAloneAsync("NosCore.WebApi", database.Name, "Successfully Loaded!", home.FullName);

                var warnings = written.Where(line => ProblemLevels.Any(level => $": {line}".Contains(level, StringComparison.Ordinal)));
                Assert.AreEqual("", string.Join(Environment.NewLine, warnings));
            }
            finally
            {
                home.Delete(true);
            }
        }

        private static readonly string[] ProblemLevels = [": WARN ", ": EROR ", ": FATL "];

        [TestMethod]
        [DataRow("NosCore.MasterServer")]
        [DataRow("NosCore.LoginServer")]
        [DataRow("NosCore.WorldServer")]
        [DataRow("NosCore.WebApi")]
        public async Task AServerOnADatabaseThatIsBehindSaysSoInsteadOfStarting(string server)
        {
            _ = Harness.Stack;
            await using var behind = await TestDatabase.TryCreateAsync(migrationsBehind: 1)
                ?? throw new InvalidOperationException("PostgreSQL stopped answering.");

            var written = await ServerStack.StartAloneAsync(server, behind.Name, "migration behind this build");

            var line = written.Single(l => l.Contains("migration behind this build", StringComparison.Ordinal));
            StringAssert.StartsWith(line, "The database is 1 migration behind this build (next: ");
            StringAssert.EndsWith(line, "Run the parser to update it, then start the server again.");
        }
    }
}
