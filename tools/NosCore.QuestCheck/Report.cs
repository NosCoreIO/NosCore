//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NosCore.Packets.Enumerations;

namespace NosCore.QuestCheck;

public static class Report
{
    private const string Introduction = """
        # Quests that cannot be finished

        Written by NosCore.QuestCheck from an imported database and the scripts in `instances`. Each row is one missing thing
        and the quests that ask for it. "Held up" counts the quests that come somewhere after one of those, even when another
        road leads to them.
        """;

    private static readonly (Missing Kind, string Title)[] Sections =
    [
        (Missing.Item, "Items nothing gives"),
        (Missing.Recipe, "Items no recipe makes"),
        (Missing.TimeSpace, "Time-spaces without a script"),
        (Missing.Raid, "Raids without a script"),
        (Missing.Rule, "Quest types the server does not complete"),
    ];

    // The packet trace decides who stands on a map, so a creature it lacks is no fault of the server. A boss met only in
    // a raid or time-space with no script is listed here too.
    private static readonly (Missing Kind, string Title)[] UncountedSections =
    [
        (Missing.Monster, "Not counted: monsters neither the packet trace nor a script holds"),
        (Missing.Npc, "Not counted: people neither the packet trace nor a script holds"),
    ];

    public static string Write(IReadOnlyList<CheckedQuest> quests, QuestRules rules,
        IReadOnlyDictionary<(Missing Kind, int VNum), string> names)
    {
        // Battle pass and achievement rows share the table; their type is an item number.
        var checkedQuests = quests.Where(quest => Enum.IsDefined(quest.Type)).ToDictionary(quest => quest.Id);
        var blocked = checkedQuests.Values.SelectMany(quest => rules.BlockersOf(quest).Select(blocker => (Quest: quest, Blocker: blocker))).ToList();
        var blockedIds = blocked.Where(pair => Sections.Any(section => section.Kind == pair.Blocker.Kind)).Select(pair => pair.Quest.Id).ToHashSet();

        var page = new StringBuilder(Introduction);
        page.Append($"\n\n{blockedIds.Count} of {checkedQuests.Count} quests ask for something that is missing, and {HeldUp(blockedIds).Count} more follow one of them.");
        foreach (var (kind, title) in Sections.Concat(UncountedSections))
        {
            var rows = blocked.Where(pair => pair.Blocker.Kind == kind).GroupBy(pair => pair.Blocker.VNum)
                .OrderBy(row => row.Min(pair => pair.Quest.LevelMinimum)).ThenBy(row => row.Key).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            page.Append($"\n\n## {title}\n\n| Missing | From level | Quests | Held up |\n|---|---|---|---|");
            foreach (var row in rows)
            {
                var name = kind == Missing.Rule ? ((QuestType)row.Key).ToString() : names.GetValueOrDefault((kind, row.Key), "").Replace('^', ' ');
                page.Append($"\n| {row.Key} {name} | {row.Min(pair => pair.Quest.LevelMinimum)} | "
                    + string.Join(", ", row.Select(pair => $"{pair.Quest.Id} {pair.Quest.Title}"))
                    + $" | {HeldUp(row.Select(pair => pair.Quest.Id)).Count} |");
            }
        }

        return page.Append('\n').ToString();

        HashSet<short> HeldUp(IEnumerable<short> from)
        {
            var starts = from.ToHashSet();
            var seen = new HashSet<short>(starts);
            var waiting = new Queue<short>(starts);
            while (waiting.TryDequeue(out var id))
            {
                foreach (var next in checkedQuests.TryGetValue(id, out var quest) ? quest.Next.Where(checkedQuests.ContainsKey) : [])
                {
                    if (seen.Add(next))
                    {
                        waiting.Enqueue(next);
                    }
                }
            }

            seen.ExceptWith(blockedIds);
            seen.ExceptWith(starts);
            return seen;
        }
    }
}
