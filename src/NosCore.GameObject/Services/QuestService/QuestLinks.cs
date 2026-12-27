//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

public static class QuestLinks
{
    public static short? NextQuestFor(this QuestDto quest, CharacterClassType characterClass) =>
        quest.NextQuestId ?? characterClass switch
        {
            CharacterClassType.Swordsman => quest.SwordsmanNextQuestId,
            CharacterClassType.Archer => quest.ArcherNextQuestId,
            CharacterClassType.Mage => quest.MageNextQuestId,
            CharacterClassType.MartialArtist => quest.MartialArtistNextQuestId,
            _ => null
        };

    // The first quest of the line that starts here the character has yet to do, or null once all are done.
    // One that ends on a choice is to do again until a quest it leads to is held or done.
    public static QuestDto? FirstToDo(this IQuestCatalog quests, PlayerComponentBundle character, QuestDto first)
    {
        var done = character.Quests.Values.Where(q => q.CompletedOn != null && !q.Quest.IsRepeatable)
            .Select(q => q.QuestId).ToHashSet();
        var passed = new HashSet<short>();
        QuestDto? quest = first;
        while (quest != null && done.Contains(quest.QuestId))
        {
            if (!passed.Add(quest.QuestId))
            {
                return null;
            }

            if (quest.NextQuestFor(character.Class) is { } next)
            {
                quest = quests.GetQuest(next);
                continue;
            }

            var choices = quests.GetChoices(quest.QuestId);
            var chosen = choices.FirstOrDefault(c => character.Quests.Values.Any(q => q.QuestId == c.QuestId));
            if (choices.Count > 0 && chosen == null)
            {
                return quest;
            }

            quest = chosen;
        }

        return quest;
    }
}
