//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

public sealed class QuestDropService(IRandomProvider random) : IQuestDropService
{
    // quest.dat gives the chance out of 1 000; the few rows above it always drop.
    private const int ChanceScale = 1000;

    // A raid collect quest's fourth column repeats the amount rather than giving a chance. This one is measured on
    // two quests hunted by a party of two on the open map; whether it differs inside a raid is unknown.
    private const int RaidChance = 100;

    public IReadOnlyList<(short VNum, PlayerComponentBundle Collector)> RollDrops(IReadOnlyList<PlayerComponentBundle> collectors,
        NpcMonsterDto mob, int dropRate, short? timeSpaceId)
    {
        var drops = new List<(short, PlayerComponentBundle)>();
        foreach (var character in collectors)
        {
            foreach (var quest in OpenCollectQuests(character))
            {
                var type = quest.Quest.QuestType;
                foreach (var objective in quest.Quest.QuestObjectives.Where(o => DropsFrom(type, o, mob, timeSpaceId)))
                {
                    // An item goes on falling once its own count is full, until the whole quest is done.
                    if (objective.ItemVNum(type) is not { } vNum
                        || !Rolls(type, objective, dropRate))
                    {
                        continue;
                    }

                    drops.Add(((short)vNum, character));
                }
            }
        }

        return drops;
    }

    public bool ReplacesLoot(IEnumerable<PlayerComponentBundle> collectors, NpcMonsterDto mob, short vNum) =>
        collectors.SelectMany(OpenCollectQuests).Any(quest => quest.Quest.QuestType != QuestType.CollectInTs
            && quest.Quest.QuestObjectives.Any(o => o.FirstData == mob.NpcMonsterVNum && o.ItemVNum(quest.Quest.QuestType) == vNum));

    private static IEnumerable<CharacterQuest> OpenCollectQuests(PlayerComponentBundle character) =>
        character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null
            && q.Quest.QuestType is QuestType.Collect or QuestType.CollectInRaid or QuestType.CollectInTs);

    // A time-space collect quest names the time-space rather than a monster: any monster in it may drop the item.
    private static bool DropsFrom(QuestType type, QuestObjectiveDto objective, NpcMonsterDto mob, short? timeSpaceId) =>
        type == QuestType.CollectInTs
            ? timeSpaceId is { } id && objective.FirstData == id
            : objective.FirstData == mob.NpcMonsterVNum;

    private bool Rolls(QuestType type, QuestObjectiveDto objective, int dropRate) =>
        random.Next(0, ChanceScale) < (type == QuestType.CollectInRaid ? RaidChance : objective.FourthData ?? 0) * dropRate;
}
