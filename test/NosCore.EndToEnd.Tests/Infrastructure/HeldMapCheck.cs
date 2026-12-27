//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Fails the scenario in which work on a map waited for the database, or for another map, while it held the map: a
    // slow answer would stop everyone standing there.
    [TestClass]
    public static class HeldMapCheck
    {
        private static readonly string[] Reports =
        [
            "A map stood still for the database", "Work on one map waited on another map's executor", "The master was asked while a map was held"
        ];

        // Each line a server wrote, not its text, so the same report counts again in a later scenario.
        private static readonly HashSet<string> Known = new(ReferenceEqualityComparer.Instance);

        [GlobalTestCleanup]
        public static void NoMapStoodStill(TestContext scenario)
        {
            if (!Harness.HasStarted)
            {
                return;
            }

            var found = Harness.Stack.Lines(ServerStack.WorldServer)
                .Where(line => Reports.Any(report => line.Contains(report, StringComparison.Ordinal)))
                .Where(Known.Add)
                .Select(line => line[Reports.Max(report => line.IndexOf(report, StringComparison.Ordinal))..])
                .Distinct().ToList();
            if (scenario.CurrentTestOutcome == UnitTestOutcome.Passed)
            {
                Assert.AreEqual("", string.Join(Environment.NewLine, found),
                    "Let go of the map with MapExecutor.StepAwayAsync around the whole wait.");
            }
        }
    }
}
