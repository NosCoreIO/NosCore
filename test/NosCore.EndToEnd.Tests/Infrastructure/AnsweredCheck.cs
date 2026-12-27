//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Fails the scenario in which a player asked for something and was told nothing, neither what changed nor why not.
    [TestClass]
    public static class AnsweredCheck
    {
        private const string Report = "The player was told nothing about their";

        // Each line a server wrote, not its text, so the same report counts again in a later scenario.
        private static readonly HashSet<string> Known = new(ReferenceEqualityComparer.Instance);

        [GlobalTestCleanup]
        public static void EveryRequestWasAnswered(TestContext scenario)
        {
            if (!Harness.HasStarted)
            {
                return;
            }

            var silent = Harness.Stack.Lines(ServerStack.WorldServer)
                .Where(line => line.Contains(Report, StringComparison.Ordinal))
                .Where(Known.Add)
                .Select(line => line[(line.IndexOf(Report, StringComparison.Ordinal) + Report.Length)..].Trim())
                .Except(ExpectedBy(scenario))
                .ToList();
            if (scenario.CurrentTestOutcome == UnitTestOutcome.Passed)
            {
                Assert.AreEqual("", string.Join(", ", silent),
                    "These requests ended without a word to anyone. Tell the player what changed or why not; a handler that owes "
                    + "nothing overrides OwesAnAnswer, and a request the client never sends is a SilentRequest of the scenario.");
            }
        }

        private static IEnumerable<string> ExpectedBy(TestContext scenario) =>
            typeof(AnsweredCheck).Assembly.GetType(scenario.FullyQualifiedTestClassName)
                ?.GetMethod(scenario.TestName)
                ?.GetCustomAttributes<SilentRequestAttribute>()
                .Select(silent => silent.Header) ?? [];
    }
}
