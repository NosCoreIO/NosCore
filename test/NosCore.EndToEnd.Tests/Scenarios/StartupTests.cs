//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Tests.Shared;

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
                var written = await ServerStack.StartAloneAsync("NosCore.WebApi", database.Name, "Successfully Loaded!",
                    new() { ["HOME"] = home.FullName });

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

        [TestMethod]
        public async Task AServerOnADatabaseTheParserNeverFilledSaysSo()
        {
            _ = Harness.Stack;
            await using var empty = await TestDatabase.TryCreateAsync(PostgresServer.Migrations.Count)
                ?? throw new InvalidOperationException("PostgreSQL stopped answering.");

            await ServerStack.StartAloneAsync(ServerStack.WorldServer, empty.Name,
                "The database has not been filled yet. Run the parser to create it, then start the server again.");
        }

        // A second server that got as far as the master would take the first one's place there and end its players' sessions.
        [TestMethod]
        [DataRow("NosCore.MasterServer", "MASTER_PORT")]
        [DataRow("NosCore.LoginServer", "LOGIN_PORT")]
        [DataRow("NosCore.WorldServer", "WORLD_PORT")]
        [DataRow("NosCore.WebApi", "API_PORT")]
        public async Task AServerWhosePortIsTakenSaysWhichVariableMovesItInsteadOfStarting(string server, string variable)
        {
            _ = Harness.Stack;
            await using var database = await TestDatabase.TryCreateAsync()
                ?? throw new InvalidOperationException("PostgreSQL stopped answering.");
            using var other = new TcpListener(IPAddress.Any, 0);
            other.Start();
            var port = ((IPEndPoint)other.LocalEndpoint).Port;

            var written = await ServerStack.StartAloneAsync(server, database.Name, $"Port {port} cannot be opened",
                new() { [variable] = port.ToString() });

            var line = written.Single(l => l.Contains("cannot be opened", StringComparison.Ordinal));
            StringAssert.EndsWith(line, $"set {variable} to start this server on another port.");
            Assert.IsFalse(written.Any(l => l.Contains("Successfully Loaded", StringComparison.Ordinal)), "it stopped before it started its work");
        }

        [TestMethod]
        public async Task TheParserNamesAFolderThatDoesNotExist()
        {
            _ = Harness.Stack;
            var missing = Path.Combine(Path.GetTempPath(), "noscore-e2e-" + Guid.NewGuid().ToString("N"));

            var written = await ServerStack.StartAloneAsync("NosCore.Parser", "unused",
                $"The folder {missing} does not exist. Give --folder the parser input folder.", null, "--folder", missing);

            AssertNoStackTrace(written);
        }

        [TestMethod]
        public async Task TheParserNamesTheFileItsFolderLacks()
        {
            _ = Harness.Stack;
            await using var database = await TestDatabase.TryCreateAsync()
                ?? throw new InvalidOperationException("PostgreSQL stopped answering.");
            var folder = Directory.CreateTempSubdirectory("noscore-e2e-input-");

            try
            {
                var written = await ServerStack.StartAloneAsync("NosCore.Parser", database.Name,
                    "is missing. Run the parser again once the folder holds every file", null, "--folder", folder.FullName);

                StringAssert.Contains(written.Single(l => l.Contains("is missing.", StringComparison.Ordinal)), folder.FullName);
                AssertNoStackTrace(written);
            }
            finally
            {
                folder.Delete(true);
            }
        }

        private static void AssertNoStackTrace(IEnumerable<string> written) =>
            Assert.IsFalse(written.Any(l => l.StartsWith("   at ", StringComparison.Ordinal)), string.Join(Environment.NewLine, written));
    }
}
