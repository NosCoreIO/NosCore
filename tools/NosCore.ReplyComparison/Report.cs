//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NosCore.ReplyComparison;

public static class Report
{
    private const int EnoughTimes = 5;
    private const double OftenEnough = 0.2;

    public static string Write(ReplyRates official, ReplyRates recorded)
    {
        var text = new StringBuilder("# Replies compared\n");
        var shared = official.Actions.Keys.Where(recorded.Actions.ContainsKey).Order(StringComparer.Ordinal)
            .Select(action => (Name: action, Official: official.Actions[action], NosCore: recorded.Actions[action])).ToList();

        Section("The official server replies, NosCore never does", shared.SelectMany(action =>
            Differences(action.Name, action.Official, action.Official.Rate, action.NosCore)));
        Section("NosCore replies, the official server never does", shared.SelectMany(action =>
            Differences(action.Name, action.NosCore, action.NosCore.RateBeforeNextAction, action.Official)));
        Section("Official actions no recording has", official.Actions
            .Where(action => !recorded.Actions.ContainsKey(action.Key))
            .OrderByDescending(action => action.Value.Count).ThenBy(action => action.Key, StringComparer.Ordinal)
            .Select(action => $"- `{action.Key}`, {action.Value.Count} times"));
        return text.ToString();

        void Section(string title, IEnumerable<string> lines)
        {
            text.Append($"\n## {title}\n\n");
            foreach (var line in lines.DefaultIfEmpty("Nothing."))
            {
                text.Append(line).Append('\n');
            }
        }
    }

    private static IEnumerable<string> Differences(string action, ReplyRates.Tally one, Func<string, double> rate,
        ReplyRates.Tally other) =>
        one.Count < EnoughTimes || other.Count < EnoughTimes
            ? []
            : one.Replies.Where(reply => rate(reply) >= OftenEnough && !other.HasSeen(reply))
                .OrderByDescending(rate).ThenBy(reply => reply, StringComparer.Ordinal)
                .Select(reply => $"- `{action}` then `{reply}`: {rate(reply):P0} of {one.Count} times, never in {other.Count}");
}
