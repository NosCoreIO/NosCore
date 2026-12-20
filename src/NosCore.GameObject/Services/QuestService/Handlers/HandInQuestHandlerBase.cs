//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.QuestService.Handlers;

// Talking to the NPC while carrying the items hands them all in at once; carrying them alone does
// not count, so a q_pay step cannot pay out before it.
public abstract class HandInQuestHandlerBase(IInventoryService inventoryService) : ItemQuestHandlerBase
{
    protected IInventoryService InventoryService { get; } = inventoryService;

    public override async Task<ItemQuestProgress> OnNpcDialogRequestedAsync(PlayerComponentBundle character, CharacterQuest quest, short npcVNum)
    {
        var due = quest.Quest.QuestObjectives
            .Where(o => o.NpcVNum(QuestType) == npcVNum && o.ItemVNum(QuestType) != null
                && !(quest.ObjectiveProgress.TryGetValue(o.QuestObjectiveId, out var c) && c >= quest.RequiredAmount(o)))
            .ToList();
        if (due.Count == 0)
        {
            return ItemQuestProgress.None;
        }

        if (due.Any(o => character.Inventory.CountItem(o.ItemVNum(QuestType).GetValueOrDefault()) < quest.RequiredAmount(o)))
        {
            await OnItemsMissingAsync(character);
            return ItemQuestProgress.None;
        }

        foreach (var objective in due)
        {
            var amount = quest.RequiredAmount(objective);
            var packets = InventoryService.RemoveItemAmountByVNum(character, objective.ItemVNum(QuestType).GetValueOrDefault(), amount);
            quest.ObjectiveProgress[objective.QuestObjectiveId] = amount;
            await character.SendPacketsAsync(packets);
        }

        await OnHandedInAsync(character, npcVNum);
        return Outcome(quest, true);
    }

    // The NPC asked for the quest's items but the bag lacks some; its usual dialog follows.
    protected virtual Task OnItemsMissingAsync(PlayerComponentBundle character) => Task.CompletedTask;

    protected virtual Task OnHandedInAsync(PlayerComponentBundle character, short npcVNum) => Task.CompletedTask;
}
