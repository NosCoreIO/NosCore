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
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.QuestService;

public sealed class QuestDropService(INpcCombatCatalog catalog, IRandomProvider random) : IQuestDropService
{
    // The rate is read per 10 000 like monster drops: the rows at 10 000 are bosses that
    // always drop, but rows of 25 items at 100 make for long hunts, so the scale is doubtful.
    private const int ChanceScale = 10000;

    public IReadOnlyList<(short VNum, PlayerComponentBundle Collector)> RollDrops(IReadOnlyList<PlayerComponentBundle> collectors,
        NpcMonsterDto mob, int dropRate, short? timeSpaceId)
    {
        var drops = new List<(short, PlayerComponentBundle)>();
        var ownDrops = catalog.GetDrops(mob.NpcMonsterVNum).Select(d => (int)d.VNum).ToHashSet();
        var rolledForParty = new HashSet<(Group Party, int VNum)>();
        foreach (var character in collectors)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null
                         && q.Quest.QuestType is QuestType.Collect or QuestType.CollectInRaid or QuestType.CollectInTs))
            {
                var type = quest.Quest.QuestType;
                foreach (var objective in quest.Quest.QuestObjectives.Where(o => DropsFrom(type, o, mob, timeSpaceId)))
                {
                    // A raid collect item counts for every member of the party that picks it up, so it falls once per party.
                    if (objective.ItemVNum(type) is not { } vNum
                        || ownDrops.Contains(vNum)
                        || Held(character, quest, objective, vNum) >= quest.RequiredAmount(objective)
                        || (type == QuestType.CollectInRaid && !rolledForParty.Add((character.Group, vNum)))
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

    // A time-space collect quest names the time-space rather than a monster: any monster in it may drop the item.
    private static bool DropsFrom(QuestType type, QuestObjectiveDto objective, NpcMonsterDto mob, short? timeSpaceId) =>
        type == QuestType.CollectInTs
            ? timeSpaceId is { } id && objective.FirstData == id
            : objective.FirstData == mob.NpcMonsterVNum;

    // A picked-up quest drop goes to the quest's count rather than the bag, so the count is what is held so far.
    private static int Held(PlayerComponentBundle character, CharacterQuest quest, QuestObjectiveDto objective, int vNum) =>
        quest.Quest.QuestType == QuestType.CollectInRaid
            ? quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId)
            : System.Math.Max(quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId),
                character.Inventory.CountItem(vNum));

    // A raid collect quest's fourth column repeats the amount rather than giving a chance, so every kill drops one.
    private bool Rolls(QuestType type, QuestObjectiveDto objective, int dropRate) =>
        type == QuestType.CollectInRaid
        || random.Next(0, ChanceScale) < (objective.FourthData ?? 0) * dropRate;
}
