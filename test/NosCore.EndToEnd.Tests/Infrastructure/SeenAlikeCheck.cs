//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Two players on one map see the others there alike, however long each has been watching: a change that is not told to
    // those already there, or is lost on them when something else is shown, fails the scenario that made it.
    [TestClass]
    public static class SeenAlikeCheck
    {
        private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(3);

        private static readonly ConcurrentDictionary<TestClient, bool> Playing = new();

        private static readonly ConcurrentQueue<string> Found = new();

        public static void Arrived(TestClient client) => Playing[client] = true;

        public static void Gone(TestClient client) => Playing.TryRemove(client, out _);

        // The last moment at which this client and the others still see each other.
        public static async Task LeavingAsync(TestClient client)
        {
            var others = Playing.Keys.Where(other => other != client && other.IsPlaying && MapView.Of(client.Received).Sees(other.CharacterId)
                && MapView.Of(other.Received).Sees(client.CharacterId)).ToList();
            foreach (var other in others)
            {
                foreach (var difference in await DifferencesAsync(client, other))
                {
                    Found.Enqueue(difference);
                }
            }
        }

        // What reaches the two a moment apart is waited for.
        public static async Task<IReadOnlyList<string>> DifferencesAsync(TestClient one, TestClient other, long? of = null)
        {
            var until = DateTime.UtcNow + LongestWait;
            while (true)
            {
                var (seen, met) = (MapView.Of(one.Received), MapView.Of(other.Received));
                var differences = seen.Players.Union(met.Players)
                    .Where(id => id != one.CharacterId && id != other.CharacterId && (of ?? id) == id)
                    .SelectMany(id => seen.DifferencesFrom(met, id).Select(difference => $"player {id}, {difference}"))
                    .ToList();
                if (differences.Count == 0 || DateTime.UtcNow > until)
                {
                    return differences;
                }

                await Task.Delay(100);
            }
        }

        [GlobalTestCleanup]
        public static void EveryoneSawTheSame(TestContext scenario)
        {
            var found = new List<string>();
            while (Found.TryDequeue(out var difference))
            {
                found.Add(difference);
            }

            if (scenario.CurrentTestOutcome == UnitTestOutcome.Passed && found.Count > 0)
            {
                Assert.Fail($"Two players on one map see another one differently:{Environment.NewLine}{string.Join(Environment.NewLine, found.Distinct())}");
            }
        }
    }
}
