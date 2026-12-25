//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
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
            .Select(line => new SentReply(line.Time, line.Packet, new Lazy<string?>(() => names.Reply(line.Packet)))).ToList();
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
            tally.AddSequence(after.Where(reply => reply.Name.Value != null)
                .DistinctBy(reply => reply.Name.Value)
                .Select(reply => new Answer(reply.Name.Value ?? string.Empty, reply.Time - time, reply.Packet)).ToList());
        }
    }

    private static bool IsNear(TimeSpan one, TimeSpan other) => (one - other).Duration() <= Window;

    private static HashSet<string> NamesOf(IEnumerable<SentReply> replies) =>
        replies.Select(reply => reply.Name.Value).OfType<string>().ToHashSet();

    private readonly record struct SentReply(TimeSpan Time, string Packet, Lazy<string?> Name);

    public readonly record struct Answer(string Reply, TimeSpan Delay, string Packet);

    public sealed class Tally
    {
        // Enough to tell an order or a delay, and a walk is recorded hundreds of thousands of times.
        private const int EnoughSequences = 2000;
        private const int LongestNumber = 5;

        private readonly Dictionary<string, Seen> _replies = new();
        private readonly List<IReadOnlyList<Answer>> _sequences = [];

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

        public void AddSequence(IReadOnlyList<Answer> replies)
        {
            if (_sequences.Count < EnoughSequences)
            {
                _sequences.Add(replies);
            }
        }

        public IReadOnlyList<TimeSpan> Delays(string reply) =>
            _sequences.SelectMany(sequence => sequence.Where(sent => sent.Reply == reply).Select(sent => sent.Delay)).Order().ToList();

        // The number a field nearly always holds, by its place in the packet. Ids of players and mates are longer than
        // anything here, so none gets out.
        public IReadOnlyDictionary<int, int> UsualNumbers(string reply, int enoughTimes, double nearlyAlways)
        {
            var packets = _sequences.SelectMany(sequence => sequence.Where(sent => sent.Reply == reply)).Select(sent => sent.Packet.Split(' ')).ToList();
            return packets.Count < enoughTimes
                ? new Dictionary<int, int>()
                : Enumerable.Range(1, packets.Max(packet => packet.Length) - 1)
                    .Select(place => (Place: place, Most: packets.Select(packet => packet.ElementAtOrDefault(place) ?? string.Empty).CountBy(value => value).MaxBy(value => value.Value)))
                    .Where(field => field.Most.Value >= nearlyAlways * packets.Count && field.Most.Key.Length <= LongestNumber && int.TryParse(field.Most.Key, out _))
                    .ToDictionary(field => field.Place, field => int.Parse(field.Most.Key, CultureInfo.InvariantCulture));
        }

        public (int Before, int After) Order(string first, string second)
        {
            var before = 0;
            var after = 0;
            foreach (var sequence in _sequences)
            {
                var firstAt = -1;
                var secondAt = -1;
                for (var at = 0; at < sequence.Count; at++)
                {
                    firstAt = sequence[at].Reply == first ? at : firstAt;
                    secondAt = sequence[at].Reply == second ? at : secondAt;
                }

                if (firstAt < 0 || secondAt < 0)
                {
                    continue;
                }

                before += firstAt < secondAt ? 1 : 0;
                after += firstAt > secondAt ? 1 : 0;
            }

            return (before, after);
        }

        private double RateOf(int times, string reply) => Math.Max(0, times - _replies.GetValueOrDefault(reply).Before) / (double)Count;

        private readonly record struct Seen(int After, int BeforeNextAction, int Before);
    }
}
