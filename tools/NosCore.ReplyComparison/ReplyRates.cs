//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.ReplyComparison;

// How often each reply follows each client action. What the rest of the map sends arrives just as often before an
// action as after it, so a reply counts only by how much more often it comes after.
public sealed class ReplyRates(PacketNames names)
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    private readonly Dictionary<string, Tally> _actions = new();

    public IReadOnlyDictionary<string, Tally> Actions => _actions;

    public void Add(IReadOnlyList<CapturedLine> capture)
    {
        // Windows overlap, and reading a packet is most of the work.
        var replies = capture.Where(line => !line.FromClient)
            .Select(line => new SentReply(line.Time, new Lazy<string?>(() => names.Reply(line.Packet)))).ToList();
        var sent = 0;
        for (var at = 0; at < capture.Count; at++)
        {
            if (!capture[at].FromClient)
            {
                sent++;
                continue;
            }

            if (names.Action(capture[at].Packet) is not { } action)
            {
                continue;
            }

            if (!_actions.TryGetValue(action, out var tally))
            {
                _actions[action] = tally = new Tally();
            }

            var beforeNextAction = 0;
            while (at + beforeNextAction + 1 < capture.Count && !capture[at + beforeNextAction + 1].FromClient)
            {
                beforeNextAction++;
            }

            var time = capture[at].Time;
            var after = Enumerable.Range(sent, replies.Count - sent).Select(i => replies[i])
                .TakeWhile(reply => IsNear(reply.Time, time)).ToList();
            var before = Enumerable.Range(1, sent).Select(back => replies[sent - back]).TakeWhile(reply => IsNear(reply.Time, time));
            tally.Add(NamesOf(after), NamesOf(after.Take(beforeNextAction)), NamesOf(before));
        }
    }

    private static bool IsNear(TimeSpan one, TimeSpan other) => (one - other).Duration() <= Window;

    private static HashSet<string> NamesOf(IEnumerable<SentReply> replies) =>
        replies.Select(reply => reply.Name.Value).OfType<string>().ToHashSet();

    private readonly record struct SentReply(TimeSpan Time, Lazy<string?> Name);

    public sealed class Tally
    {
        private readonly Dictionary<string, Seen> _replies = new();

        public int Count { get; private set; }

        public IEnumerable<string> Replies => _replies.Keys;

        // A person's client walks and polls between an action and its reply, so everything in the window counts.
        public double Rate(string reply) => RateOf(_replies.GetValueOrDefault(reply).After, reply);

        // A scenario acts again as soon as it can, and what comes from then on may answer the later action.
        public double RateBeforeNextAction(string reply) => RateOf(_replies.GetValueOrDefault(reply).BeforeNextAction, reply);

        public bool HasSeen(string reply) => _replies.GetValueOrDefault(reply).After > 0;

        public void Add(IReadOnlySet<string> after, IReadOnlySet<string> beforeNextAction, IReadOnlySet<string> before)
        {
            Count++;
            foreach (var reply in after.Union(before))
            {
                var seen = _replies.GetValueOrDefault(reply);
                _replies[reply] = new Seen(seen.After + One(after), seen.BeforeNextAction + One(beforeNextAction), seen.Before + One(before));

                int One(IReadOnlySet<string> replies) => replies.Contains(reply) ? 1 : 0;
            }
        }

        private double RateOf(int times, string reply) => Math.Max(0, times - _replies.GetValueOrDefault(reply).Before) / (double)Count;

        private readonly record struct Seen(int After, int BeforeNextAction, int Before);
    }
}
