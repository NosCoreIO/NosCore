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
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.QuestService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    [UsedImplicitly]
    public sealed class ItemQuestProgressHandler(
        IQuestService questService,
        IEnumerable<IQuestTypeHandler> questTypeHandlers,
        ILogger<ItemQuestProgressHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        [UsedImplicitly]
        public Task Handle(ItemsReceivedEvent evt) =>
            AdvanceAsync(evt.Character, (h, q) => h.OnItemsReceivedAsync(evt.Character, q, evt.VNum));

        [UsedImplicitly]
        public Task Handle(PartyItemPickedUpEvent evt) =>
            AdvanceAsync(evt.Character, (h, q) => h.OnPartyItemPickedUpAsync(evt.Character, q, evt.VNum));

        [UsedImplicitly]
        public Task Handle(ItemProducedEvent evt) =>
            AdvanceAsync(evt.Character, (h, q) => h.OnItemProducedAsync(evt.Character, q, evt.VNum, evt.Amount));

        [UsedImplicitly]
        public Task Handle(ItemUsedEvent evt)
        {
            PlayerComponentBundle character = evt.ClientSession.Character;
            var vNum = evt.InventoryItem.ItemInstance.ItemVNum;
            var target = evt.Packet.VisualType switch
            {
                VisualType.Npc => character.MapInstance.GetNpcById((int)evt.Packet.VisualId)?.NpcMonster,
                VisualType.Monster => character.MapInstance.GetMonsterById((int)evt.Packet.VisualId)?.NpcMonster,
                _ => null
            };
            return AdvanceAsync(character, (h, q) => h.OnItemUsedAsync(character, q, vNum, target?.NpcMonsterVNum));
        }

        [UsedImplicitly]
        public Task Handle(NpcTalkedEvent evt) =>
            evt.Npc.NpcMonster is { } npc
                ? AdvanceAsync(evt.Character, evt.OpenQuests, (h, q) => h.OnNpcDialogRequestedAsync(evt.Character, q, npc.NpcMonsterVNum))
                : Task.CompletedTask;

        private Task AdvanceAsync(PlayerComponentBundle character,
            Func<IItemQuestTypeHandler, CharacterQuest, Task<ItemQuestProgress>> step) =>
            AdvanceAsync(character, character.Quests.Values.ToList(), step);

        private async Task AdvanceAsync(PlayerComponentBundle character, IReadOnlyList<CharacterQuest> quests,
            Func<IItemQuestTypeHandler, CharacterQuest, Task<ItemQuestProgress>> step)
        {
            foreach (var quest in quests.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null))
            {
                var handler = questTypeHandlers.OfType<IItemQuestTypeHandler>().FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler == null)
                {
                    continue;
                }

                try
                {
                    switch (await step(handler, quest))
                    {
                        case ItemQuestProgress.Progressed:
                            await character.SendPacketAsync(quest.GenerateQstiPacket(false));
                            break;
                        case ItemQuestProgress.Completed:
                            await questService.CompleteQuestAsync(character, quest);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.ITEM_QUEST_PROGRESS_FAILED],
                        quest.QuestId, character.CharacterId);
                    NosCoreMetrics.RecordFailure(FailureBoundary.GameEvent);
                }
            }
        }
    }
}
