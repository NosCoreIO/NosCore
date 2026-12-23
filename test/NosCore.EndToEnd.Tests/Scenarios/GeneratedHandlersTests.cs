//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class GeneratedHandlersTests
    {
        // A server only runs the message handlers generated into its project. When they are out of
        // date this writes them again, so the files to commit are already in place when it fails.
        [TestMethod]
        [DataRow("NosCore.MasterServer")]
        [DataRow("NosCore.LoginServer")]
        [DataRow("NosCore.WorldServer")]
        [DataRow("NosCore.WebApi")]
        public async Task TheHandlersInAServerProjectAreTheOnesItGenerates(string server)
        {
            _ = Harness.Stack;
            var folder = Path.Combine(ServerStack.RepositoryRoot(), "src", server, "Internal", "Generated");
            var committed = Read(folder);

            Assert.AreEqual(0, await ServerStack.RunAloneAsync(server, Harness.Database.Name, "codegen"));

            var generated = Read(folder);
            CollectionAssert.AreEquivalent(committed.Keys.ToList(), generated.Keys.ToList(),
                $"{server} handles other messages than its generated handlers; they were written again, commit them.");
            foreach (var (file, code) in generated)
            {
                Assert.AreEqual(committed[file], code, $"{file} was out of date and was written again; commit it.");
            }
        }

        private static Dictionary<string, string> Read(string folder) => Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                .ToDictionary(file => Path.GetRelativePath(folder, file), file => File.ReadAllText(file).ReplaceLineEndings("\n"))
            : new Dictionary<string, string>();
    }
}
