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
    private const double NearlyAlways = 0.9;
    private static readonly TimeSpan NoticeableDelay = TimeSpan.FromMilliseconds(150);

    public static string Write(ReplyRates official, ReplyRates recorded)
    {
        var text = new StringBuilder("# Replies compared\n");
        var shared = official.Actions.Keys.Where(recorded.Actions.ContainsKey).Order(StringComparer.Ordinal)
            .Select(action => (Name: action, Official: official.Actions[action], NosCore: recorded.Actions[action])).ToList();

        Section("The official server replies, NosCore never does", shared.SelectMany(action =>
            Differences(action.Name, action.Official, action.Official.Rate, action.NosCore)));
        Section("NosCore replies, the official server never does", shared.SelectMany(action =>
            Differences(action.Name, action.NosCore, action.NosCore.RateBeforeNextAction, action.Official)));
        Section("Replies in another order", shared.SelectMany(action => Orders(action.Name, action.Official, action.NosCore)));
        Section("Replies after another delay", shared.SelectMany(action => Delays(action.Name, action.Official, action.NosCore)));
        Section("Replies with another number in a field", shared.SelectMany(action => Numbers(action.Name, action.Official, action.NosCore)));
        Section("Official actions no recording has", official.Actions
            .Where(action => !recorded.Actions.ContainsKey(action.Key))
            .OrderByDescending(action => action.Value.Count).ThenBy(action => action.Key, StringComparer.Ordinal)
            .Select(action => $"- `{action.Key}`, {action.Value.Count} times: {UsualReplies(action.Value)}"));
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

    private static IEnumerable<string> Orders(string action, ReplyRates.Tally official, ReplyRates.Tally recorded)
    {
        var replies = SharedReplies(official, recorded);
        return from first in replies
            from second in replies
            where first != second
            let expected = official.Order(first, second)
            let found = recorded.Order(second, first)
            where IsSettled(expected) && IsSettled(found)
            select $"- `{action}`: `{first}` before `{second}` {expected.Before} of {expected.Before + expected.After} times, after it {found.Before} of {found.Before + found.After} in NosCore";

        static bool IsSettled((int Before, int After) order) =>
            order.Before + order.After >= EnoughTimes && order.Before >= NearlyAlways * (order.Before + order.After);
    }

    private static IEnumerable<string> Delays(string action, ReplyRates.Tally official, ReplyRates.Tally recorded) =>
        from reply in SharedReplies(official, recorded)
        let expected = official.Delays(reply)
        let found = recorded.Delays(reply)
        where expected.Count >= EnoughTimes && found.Count >= EnoughTimes
        let expectedMiddle = expected[expected.Count / 2]
        let foundMiddle = found[found.Count / 2]
        where (expectedMiddle - foundMiddle).Duration() >= NoticeableDelay
        select $"- `{action}` then `{reply}`: {expectedMiddle.TotalMilliseconds:F0} ms, {foundMiddle.TotalMilliseconds:F0} ms in NosCore";

    private static IEnumerable<string> Numbers(string action, ReplyRates.Tally official, ReplyRates.Tally recorded) =>
        from reply in SharedReplies(official, recorded)
        let found = recorded.UsualNumbers(reply, EnoughTimes, NearlyAlways)
        from expected in official.UsualNumbers(reply, EnoughTimes, NearlyAlways)
        where found.ContainsKey(expected.Key) && found[expected.Key] != expected.Value
        orderby reply, expected.Key
        select $"- `{action}` then `{reply}`, field {expected.Key}: {expected.Value}, {found[expected.Key]} in NosCore";

    private static string UsualReplies(ReplyRates.Tally action) =>
        string.Join(", ", action.Replies.Where(reply => action.Rate(reply) >= OftenEnough)
            .OrderByDescending(action.Rate).ThenBy(reply => reply, StringComparer.Ordinal)
            .Select(reply => $"`{reply}` {action.Rate(reply):P0}").DefaultIfEmpty("nothing"));

    private static List<string> SharedReplies(ReplyRates.Tally official, ReplyRates.Tally recorded) =>
        official.Replies.Where(reply => official.Rate(reply) >= OftenEnough && recorded.Rate(reply) >= OftenEnough)
            .Order(StringComparer.Ordinal).ToList();

    private static IEnumerable<string> Differences(string action, ReplyRates.Tally one, Func<string, double> rate,
        ReplyRates.Tally other) =>
        one.Count < EnoughTimes || other.Count < EnoughTimes
            ? []
            : one.Replies.Where(reply => rate(reply) >= OftenEnough && !other.HasSeen(reply))
                .OrderByDescending(rate).ThenBy(reply => reply, StringComparer.Ordinal)
                .Select(reply => $"- `{action}` then `{reply}`: {rate(reply):P0} of {one.Count} times, never in {other.Count}");
}
