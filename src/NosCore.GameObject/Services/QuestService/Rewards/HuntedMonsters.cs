//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public static class HuntedMonsters
{
    public static List<(NpcMonsterDto Monster, int Kills)> Of(CharacterQuest quest, INpcMonsterCatalog npcMonsters)
    {
        if (quest.Quest.QuestType is not (QuestType.Hunt or QuestType.NumberOfKill))
        {
            return [];
        }

        var hunted = new List<(NpcMonsterDto Monster, int Kills)>();
        foreach (var objective in quest.Quest.QuestObjectives)
        {
            if (npcMonsters.GetNpcMonster(objective.FirstData) is { } monster)
            {
                hunted.Add((monster, quest.ObjectiveProgress.TryGetValue(objective.QuestObjectiveId, out var kills) ? kills : 0));
            }
        }

        return hunted;
    }

    public static long Kills(CharacterQuest quest, INpcMonsterCatalog npcMonsters) => Of(quest, npcMonsters).Sum(h => (long)h.Kills);

    public static long Percent(long total, int percent) => total * percent / 100;

    // A share of a level's bar counts whole hundredths of it.
    public static long LevelPercent(long level, int percent) => level / 100 * percent;
}
