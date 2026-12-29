//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NosCore.GameObject.Ecs;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public class QuestService(List<ScriptDto> scripts,
            IQuestCatalog questCatalog, ILogger<QuestService> logger, IClock clock,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IEnumerable<IQuestTypeHandler> questTypeHandlers,
            IGameEventDispatcher gameEvents,
            IQuestRewardService questRewardService, IRandomProvider random)
        : IQuestService
    {
        // qt 1 {questId}: the client reached the place a go-to quest names. The quest is completed through the
        // same path as the walk that reaches it, so a quest already done leaves the story step where it is.
        public async Task<bool> AchieveQuestAsync(PlayerComponentBundle character, short questId)
        {
            var held = character.Quests.Values.Where(q => q.QuestId == questId).ToList();
            if (held.Count == 0)
            {
                return false;
            }

            var quest = held.FirstOrDefault(q => q.ObjectivesCompletedOn == null && q.CompletedOn == null);
            if (quest == null)
            {
                return true;
            }

            var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
            if (handler != null && await handler.ValidateAsync(character, quest))
            {
                await CompleteQuestAsync(character, quest);
            }

            return true;
        }

        public bool TakesQuestItem(PlayerComponentBundle character, short vNum, QuestItemSource source, short? fromVNum = null) =>
            QuestItemObjectives(character, vNum, source, fromVNum).Any();

        public async Task<bool> CountQuestItemAsync(PlayerComponentBundle character, short vNum, short amount, QuestItemSource source,
            short? fromVNum = null)
        {
            var wanted = QuestItemObjectives(character, vNum, source, fromVNum).ToList();
            if (wanted.FirstOrDefault() is not ({ } quest, { } objective))
            {
                return false;
            }

            // One item given by several monsters has an objective for each of them, and counts for them all.
            foreach (var (_, shared) in wanted.Where(w => w.Quest == quest))
            {
                quest.ObjectiveProgress[shared.QuestObjectiveId] = Math.Min(quest.RequiredAmount(shared),
                    quest.ObjectiveProgress.GetValueOrDefault(shared.QuestObjectiveId) + Math.Max((short)1, amount));
            }

            var type = quest.Quest.QuestType;
            var required = quest.RequiredAmount(objective);
            var count = quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId);
            await character.SendPacketAsync(character.GenerateSayi2(SayColorType.Red, QuestItemSources.ProgressMessage(type), QuestItemArgument,
                vNum, $"{count}/{required}"));
            if (quest.AreObjectivesComplete())
            {
                await CompleteQuestAsync(character, quest);
            }
            else
            {
                await character.SendPacketAsync(quest.GenerateQstiPacket(false));
            }

            return true;
        }

        private const byte QuestItemArgument = 7;

        private static IEnumerable<(CharacterQuest Quest, QuestObjectiveDto Objective)> QuestItemObjectives(PlayerComponentBundle character,
            short vNum, QuestItemSource source, short? fromVNum) =>
            character.Quests.Values
                .Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null && source.Feeds(q.Quest.QuestType))
                .SelectMany(q => q.Quest.QuestObjectives
                    .Where(o => o.ItemVNum(q.Quest.QuestType) == vNum && o.FallsForTheQuest(q.Quest.QuestType)
                        && (fromVNum is null || o.FirstData == fromVNum)
                        && q.ObjectiveProgress.GetValueOrDefault(o.QuestObjectiveId) < q.RequiredAmount(o))
                    .Select(o => (q, o)));

        public async Task GiveUpQuestAsync(PlayerComponentBundle character, int slot)
        {
            var entry = character.Quests.FirstOrDefault(q => q.Value.Slot == slot && q.Value.CompletedOn == null);
            if (entry.Value == null)
            {
                return;
            }

            lock (entry.Value)
            {
                if (entry.Value.PaymentInProgress || entry.Value.CompletedOn != null || !character.Quests.TryRemove(entry.Key, out _))
                {
                    return;
                }
            }

            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.QuestCancelled));
            await character.SendPacketAsync(character.GenerateQuestPacket());
        }

        public async Task<bool> PayQuestAsync(PlayerComponentBundle character, short questId)
        {
            var charQuest = character.Quests.Values.Where(q => q.QuestId == questId)
                .OrderBy(q => q.CompletedOn != null).FirstOrDefault();
            return charQuest != null && (charQuest.CompletedOn != null || await PayAsync(character, charQuest));
        }

        public async Task<bool> ClaimQuestAsync(PlayerComponentBundle character, int slot)
        {
            var claimed = character.Quests.Values.FirstOrDefault(q => q.Slot == slot && q.CompletedOn == null
                && q.ObjectivesCompletedOn != null);
            if (claimed == null)
            {
                return false;
            }

            await PayAsync(character, claimed);
            return true;
        }

        private async Task<bool> PayAsync(PlayerComponentBundle character, CharacterQuest charQuest)
        {
            if (!charQuest.AreObjectivesComplete())
            {
                return false;
            }

            // A disconnect can save the quest while the parcel count is still pending.
            lock (charQuest)
            {
                if (charQuest.CompletedOn != null || charQuest.PaymentInProgress)
                {
                    return false;
                }
                charQuest.PaymentInProgress = true;
            }

            try
            {
                if (!await questRewardService.GiveAsync(character, charQuest))
                {
                    return false;
                }
            }
            finally
            {
                lock (charQuest)
                {
                    charQuest.PaymentInProgress = false;
                }
            }

            ForgetEarlierRuns(character, charQuest);
            await gameEvents.RaiseAsync(new QuestCompletedEvent(character, charQuest));
            return true;
        }

        // Only the last run says whether a quest is open again; kept, the others would pile up with every day.
        private static void ForgetEarlierRuns(PlayerComponentBundle character, CharacterQuest done)
        {
            if (!done.Quest.IsRepeatable)
            {
                return;
            }

            foreach (var (id, _) in character.Quests.Where(q => q.Value.QuestId == done.QuestId && q.Value.CompletedOn < done.CompletedOn).ToList())
            {
                character.Quests.TryRemove(id, out _);
            }
        }

        public Task PayPassedStoryQuestsAsync(PlayerComponentBundle character) =>
            PayFinishedStoryQuestsAsync(character, except: scripts
                .Where(s => string.Equals(s.StepType, "quest", System.StringComparison.OrdinalIgnoreCase)
                    && s.ScriptId == character.Script?.ScriptId && s.ScriptStepId <= character.Script?.ScriptStepId)
                .MaxBy(s => s.ScriptStepId)?.Argument1);

        private async Task PayFinishedStoryQuestsAsync(PlayerComponentBundle character, short? except)
        {
            foreach (var finished in character.Quests.Values.Where(q => q.CompletedOn == null
                && q.ObjectivesCompletedOn != null && q.QuestId != except && scripts.HandOut(q.QuestId)).ToList())
            {
                await PayAsync(character, finished);
            }
        }

        private bool HasQPayStep(short questId) => scripts.Any(s =>
            string.Equals(s.StepType, "q_pay", System.StringComparison.OrdinalIgnoreCase) && s.Argument1 == questId);

        public Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId) =>
            AddQuestAsync(character, type, questId, retake: false);

        public Task<bool> RetakeQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId) =>
            AddQuestAsync(character, type, questId, retake: true);

        // The story hands out some quests more than once, such as the talk with the coach after each lesson, and so does
        // an NPC whose quest ended on a choice the player took back.
        private async Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId, bool retake)
        {
            var charQues = character.Quests.OrderByDescending(s => s.Value.CompletedOn).FirstOrDefault(s => s.Value.QuestId == questId);
            if (!charQues.Equals(new KeyValuePair<Guid, CharacterQuest>()) &&
                !charQues.Value.Quest.IsRepeatable && !(retake && charQues.Value.CompletedOn != null))
            {
                return false;
            }

            var characterQuest =
                character.Quests.FirstOrDefault(s => s.Value.QuestId == questId && s.Value.CompletedOn == null);
            if (!characterQuest.Equals(new KeyValuePair<Guid, CharacterQuest>()))
            {
                var isValid = await ValidateQuestAsync(character, questId);
                if (type != QuestActionType.Achieve)
                {
                    return isValid;
                }

                // Offering a quest still held never hands out a second copy; one whose goal is met is completed instead.
                if (isValid)
                {
                    await CompleteQuestAsync(character, characterQuest.Value);
                }

                return false;
            }

            var questDto = questCatalog.GetQuest(questId);
            if (questDto == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.QUEST_NOT_FOUND], questId);
                return true;
            }
            var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(questId).ToList() };
            GameObjectMapper.CopyTo(questDto, quest);

            if (quest.QuestType != QuestType.WinRaid && !scripts.HandOut(questId)
                && !CharacterQuest.HasFreeSlot(character.Quests.Values, quest.IsSecondary, character.SoundFlowerOffers.Keys))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TooManyQuests));
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TooManyQuests));
                return false;
            }

            if (quest.LevelMin > character.Level)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelTooLowToContinue));
                return false;
            }

            if (quest.LevelMax < character.Level)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelTooHigh));
                return false;
            }

            if (quest.IsDaily && charQues.Value?.IsDoneAt(clock.GetCurrentInstant()) == true)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DailyQuestOncePerDay));
                return false;
            }

            if (scripts.HandOut(questId))
            {
                await PayFinishedStoryQuestsAsync(character, except: null);
                // One whose prize has no room stays open and leaves the story slot to the new one.
                foreach (var unpaid in character.Quests.Values.Where(q => q.CompletedOn == null
                    && q.ObjectivesCompletedOn != null && q.Slot == CharacterQuest.StorySlot))
                {
                    unpaid.Slot = CharacterQuest.FreeSlot(character.Quests.Values, unpaid.Quest.IsSecondary,
                        offered: character.SoundFlowerOffers.Keys);
                }
            }

            var added = new CharacterQuest
            {
                CharacterId = character.VisualId,
                Id = Guid.NewGuid(),
                Quest = quest,
                QuestId = quest.QuestId,
                Slot = scripts.HandOut(quest.QuestId)
                    ? CharacterQuest.StorySlot
                    : CharacterQuest.FreeSlot(character.Quests.Values, quest.IsSecondary,
                        character.Quests.Values.Where(q => q.CompletedOn != null && q.Quest.NextQuestFor(character.Class) == quest.QuestId)
                            .OrderByDescending(q => q.CompletedOn).FirstOrDefault()?.Slot,
                        character.SoundFlowerOffers.Keys)
            };
            added.RollAmounts(random);
            character.Quests.TryAdd(added.Id, added);
            await character.SendPacketAsync(character.GenerateQuestPacket(added));
            if (questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.QuestType)?.CompletesWhenTaken(quest) == true)
            {
                await CompleteQuestAsync(character, added);
                return true;
            }

            if (quest.TargetMap != null)
            {
                await character.SendPacketAsync(quest.GenerateTargetPacket());
            }
            return true;
        }

        public Task<bool> ValidateQuestAsync(PlayerComponentBundle character, short questId)
        {
            var characterQuest = character.Quests.Values.Where(s => s.QuestId == questId)
                .OrderBy(s => s.CompletedOn != null).FirstOrDefault();
            if (characterQuest is null)
            {
                return Task.FromResult(false);
            }

            if (characterQuest.ObjectivesCompletedOn != null)
            {
                return Task.FromResult(true);
            }

            var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == characterQuest.Quest.QuestType);
            return handler?.ValidateAsync(character, characterQuest) ?? Task.FromResult(false);
        }

        public async Task OnMonsterKilledAsync(PlayerComponentBundle character, NpcMonsterDto mob)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList())
            {
                var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler == null)
                {
                    continue;
                }
                var wasComplete = quest.AreObjectivesComplete();
                await handler.OnMonsterKilledAsync(character, mob, quest);
                var isComplete = quest.AreObjectivesComplete();
                if (!wasComplete && isComplete)
                {
                    await CompleteQuestAsync(character, quest);
                }
            }
        }

        public async Task OnMonsterCapturedAsync(PlayerComponentBundle character, NpcMonsterDto mob, bool tamed = false)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList())
            {
                var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler != null && await (tamed
                        ? handler.OnMonsterTamedAsync(character, mob, quest)
                        : handler.OnMonsterCapturedAsync(character, mob, quest)))
                {
                    await CompleteQuestAsync(character, quest);
                }
            }
        }

        public async Task OnFishCaughtAsync(PlayerComponentBundle character, short fishVNum, short size)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList())
            {
                var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler != null && await handler.OnFishCaughtAsync(character, fishVNum, size, quest))
                {
                    await CompleteQuestAsync(character, quest);
                }
            }
        }

        public async Task OnEnemyPlayerDefeatedAsync(PlayerComponentBundle character)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList())
            {
                var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler != null && await handler.OnEnemyPlayerDefeatedAsync(character, quest))
                {
                    await CompleteQuestAsync(character, quest);
                }
            }
        }

        public async Task CompleteQuestAsync(PlayerComponentBundle character, CharacterQuest quest)
        {
            if (!quest.TryClaimCompletion())
            {
                return;
            }

            quest.ObjectivesCompletedOn ??= clock.GetCurrentInstant();

            var waitsForClaim = HasQPayStep(quest.QuestId) || questRewardService.HasRewards(quest.QuestId);
            if (!waitsForClaim)
            {
                quest.CompletedOn ??= clock.GetCurrentInstant();
            }

            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.QuestComplete));
            if (quest.Quest.TargetMap != null)
            {
                await character.SendPacketAsync(quest.Quest.GenerateTargetOffPacket());
            }
            await character.SendPacketAsync(quest.GenerateQstiPacket(false));

            if (!waitsForClaim)
            {
                await questRewardService.GiveAsync(character, quest);
                ForgetEarlierRuns(character, quest);
                await gameEvents.RaiseAsync(new QuestCompletedEvent(character, quest));
            }
        }
    }
}
