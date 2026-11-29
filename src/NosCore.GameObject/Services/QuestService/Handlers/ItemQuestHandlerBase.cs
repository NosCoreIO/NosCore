//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

public abstract class ItemQuestHandlerBase : IItemQuestTypeHandler
{
    private const byte ItemArgument = 7;

    public abstract QuestType QuestType { get; }

    public Task<bool> ValidateAsync(PlayerComponentBundle character, CharacterQuest quest) =>
        Task.FromResult(quest.AreObjectivesComplete());

    public virtual Task<ItemQuestProgress> OnItemsReceivedAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum) =>
        Task.FromResult(ItemQuestProgress.None);

    public virtual Task<ItemQuestProgress> OnItemProducedAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum, short amount) =>
        OnItemsReceivedAsync(character, quest, vNum);

    public virtual Task<ItemQuestProgress> OnItemUsedAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum) =>
        Task.FromResult(ItemQuestProgress.None);

    public virtual Task<ItemQuestProgress> OnItemWornAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum) =>
        Task.FromResult(ItemQuestProgress.None);

    public virtual Task<ItemQuestProgress> OnNpcDialogRequestedAsync(PlayerComponentBundle character, CharacterQuest quest, short npcVNum) =>
        Task.FromResult(ItemQuestProgress.None);

    public virtual Task<ItemQuestProgress> OnPartyItemPickedUpAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum) =>
        Task.FromResult(ItemQuestProgress.None);

    protected static bool RaiseProgress(CharacterQuest quest, QuestObjectiveDto objective, int value)
    {
        var required = objective.RequiredAmount(quest.Quest.QuestType);
        var capped = required > 0 ? Math.Min(value, required) : value;
        var previous = quest.ObjectiveProgress.TryGetValue(objective.QuestObjectiveId, out var p) ? p : 0;
        if (capped <= previous)
        {
            return false;
        }

        quest.ObjectiveProgress[objective.QuestObjectiveId] = capped;
        return true;
    }

    // The objective follows how many of the item the bag holds, so dropping or selling one lowers nothing already counted.
    protected ItemQuestProgress ProgressToBagCount(PlayerComponentBundle character, CharacterQuest quest, short vNum)
    {
        var progressed = false;
        foreach (var objective in quest.Quest.QuestObjectives.Where(o => o.ItemVNum(QuestType) == vNum))
        {
            progressed |= RaiseProgress(quest, objective, character.InventoryService.CountItem(vNum));
        }

        return Outcome(quest, progressed);
    }

    // Like ProgressToBagCount, and calls out the new count in the chat.
    protected async Task<ItemQuestProgress> CollectToBagCountAsync(PlayerComponentBundle character, CharacterQuest quest, short vNum)
    {
        var progressed = false;
        foreach (var objective in quest.Quest.QuestObjectives.Where(o => o.ItemVNum(QuestType) == vNum))
        {
            if (!RaiseProgress(quest, objective, character.InventoryService.CountItem(vNum)))
            {
                continue;
            }

            progressed = true;
            await character.SendPacketAsync(ProgressLine(character, Game18NConstString.Collected, quest, objective));
        }

        return Outcome(quest, progressed);
    }

    // The chat line naming the item and where its objective now stands, e.g. "1155 2/3".
    protected Sayi2Packet ProgressLine(PlayerComponentBundle character, Game18NConstString message, CharacterQuest quest,
        QuestObjectiveDto objective) =>
        character.GenerateSayi2(SayColorType.Red, message, ItemArgument, objective.ItemVNum(QuestType).GetValueOrDefault(),
            $"{quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId)}/{objective.RequiredAmount(QuestType)}");

    protected static ItemQuestProgress Outcome(CharacterQuest quest, bool progressed) =>
        !progressed ? ItemQuestProgress.None
        : quest.AreObjectivesComplete() ? ItemQuestProgress.Completed
        : ItemQuestProgress.Progressed;
}
