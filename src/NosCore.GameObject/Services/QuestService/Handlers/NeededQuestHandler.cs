//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// Talking to the NPC while carrying every listed item in its amount completes the quest; the NPC only looks at
// them, so nothing is taken.
[UsedImplicitly]
public sealed class NeededQuestHandler : ItemQuestHandlerBase
{
    public override QuestType QuestType => QuestType.Needed;

    public override Task<ItemQuestProgress> OnNpcDialogRequestedAsync(PlayerComponentBundle character, CharacterQuest quest, short npcVNum)
    {
        var objectives = quest.Quest.QuestObjectives;
        if (objectives.All(o => o.NpcVNum(QuestType) != npcVNum)
            || objectives.Any(o => o.ItemVNum(QuestType) is not { } item
                || character.Inventory.CountItem(item) < System.Math.Max(1, quest.RequiredAmount(o))))
        {
            return Task.FromResult(ItemQuestProgress.None);
        }

        foreach (var objective in objectives)
        {
            quest.ObjectiveProgress[objective.QuestObjectiveId] = quest.RequiredAmount(objective);
        }

        return Task.FromResult(ItemQuestProgress.Completed);
    }
}
