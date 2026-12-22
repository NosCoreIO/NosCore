//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NosCore.GameObject.Ecs;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Services.QuestService
{
    public class QuestService(List<ScriptDto> scripts, List<ScriptOfferDto> scriptOffers,
            IOptions<WorldConfiguration> worldConfiguration, IQuestCatalog questCatalog, ILogger<QuestService> logger, IClock clock,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IEnumerable<IQuestTypeHandler> questTypeHandlers,
            IGameEventDispatcher gameEvents,
            IQuestRewardService questRewardService, IScriptRunRewardService scriptRunRewardService, TimeProvider time, IRandomProvider random)
        : IQuestService
    {
        public Task RunScriptAsync(PlayerComponentBundle character) => RunScriptAsync(character, null);
        public async Task RunScriptAsync(PlayerComponentBundle character, ScriptClientPacket? packet)
        {
            if (character.CurrentScriptId == null && worldConfiguration.Value.SceneOnCreate)
            {
                await character.SendPacketAsync(new ScenePacket { SceneId = 40 });
            }

            if (packet is { Type: QuestActionType.Achieve, FirstArgument: { } run, SecondArgument: null })
            {
                await OfferRunTeleportAsync(character, run);
                return;
            }

            if (packet != null)
            {
                if (!await CheckScriptStateAsync(packet, character))
                {
                    return;
                }
            }

            var orderedScripts = scripts.OrderBy(s => s.ScriptId).ThenBy(s => s.ScriptStepId).ToList();
            var nextScript = orderedScripts.FirstOrDefault(s => (s.ScriptId == (character.Script?.ScriptId ?? 0)) && (s.ScriptStepId > (character.Script?.ScriptStepId ?? 0))) ??
                orderedScripts.FirstOrDefault(s => s.ScriptId > (character.Script?.ScriptId ?? 0));
            if (nextScript == null)
            {
                return;
            }

            if (nextScript.ScriptId != character.Script?.ScriptId
                && scriptOffers.FirstOrDefault(o => o.ScriptId == nextScript.ScriptId) is { } offer)
            {
                if (offer.RequiredScriptId == character.Script?.ScriptId)
                {
                    await PointAtOfferAsync(character, offer);
                }

                return;
            }

            await StartScriptStepAsync(character, nextScript);
        }

        // The client reports each run step it plays as "script 1 <run>": a run hands over its rewards, and one with
        // a destination asks to teleport there.
        private async Task OfferRunTeleportAsync(PlayerComponentBundle character, short run)
        {
            if (character.Script is not { StepType: "run" } current || current.Argument1 != run)
            {
                return;
            }

            await scriptRunRewardService.GiveAsync(character, current);
            if (current is not { TeleportMapId: { } mapId, TeleportX: { } x, TeleportY: { } y } step)
            {
                return;
            }

            character.OfferedScriptTeleport = step;
            await character.SendPacketAsync(new DlgiPacket
            {
                YesPacket = new ClientGuriPacket { Type = GuriPacketType.ScriptTeleport, Argument = mapId, VisualId = x, Data = y },
                NoPacket = new ClientGuriPacket { Type = GuriPacketType.ScriptTeleportDeclined, IsWrittenWithoutHash = true },
                Question = Game18NConstString.TeleportNow
            });
        }

        private async Task PointAtOfferAsync(PlayerComponentBundle character, ScriptOfferDto offer)
        {
            await character.SendPacketAsync(offer.GenerateQnpcPacket(taken: false));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ClickButtonToSearachNewQuests));
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ClickButtonToSearachNewQuests));
        }

        public bool CanTakeScriptOffer(PlayerComponentBundle character, short npcVNum, byte scriptId)
        {
            return FindScriptOffer(character, npcVNum, scriptId) != null;
        }

        public async Task<bool> TakeScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId)
        {
            var offer = FindScriptOffer(character, npcVNum, scriptId);
            var current = character.Script;
            if (offer == null || current == null)
            {
                return false;
            }

            if (scripts.Any(s => s.ScriptId == current.ScriptId && s.ScriptStepId > current.ScriptStepId))
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AlreadyAMainQuest));
                return false;
            }

            var firstStep = scripts.Where(s => s.ScriptId == scriptId).MinBy(s => s.ScriptStepId);
            if (firstStep == null)
            {
                return false;
            }

            await StartScriptStepAsync(character, firstStep);
            await character.SendPacketAsync(offer.GenerateQnpcPacket(taken: true));
            return true;
        }

        private ScriptOfferDto? FindScriptOffer(PlayerComponentBundle character, short npcVNum, byte scriptId)
        {
            var offer = scriptOffers.FirstOrDefault(o => o.ScriptId == scriptId && o.NpcVNum == npcVNum);
            return offer != null && character.Level >= offer.LevelMinimum && character.Script?.ScriptId == offer.RequiredScriptId
                ? offer
                : null;
        }

        private async Task StartScriptStepAsync(PlayerComponentBundle character, ScriptDto nextScript)
        {
            character.Script = nextScript;
            await character.SendPacketAsync(new ScriptPacket()
            {
                ScriptId = nextScript.ScriptId,
                ScriptStepId = nextScript.ScriptStepId
            });
        }

        public Task RunCurrentScriptStepAsync(PlayerComponentBundle character, QuestActionType type)
        {
            var script = character.Script;
            if (script == null)
            {
                return Task.CompletedTask;
            }

            return RunScriptAsync(character, new ScriptClientPacket
            {
                Type = type,
                FirstArgument = script.Argument1,
                SecondArgument = script.ScriptId,
                ThirdArgument = script.ScriptStepId,
            });
        }

        // qt 1 {questId}: the client reached the place a go-to quest names. The quest is completed through the
        // same path as the walk that reaches it, so a quest already done leaves the story step where it is.
        public async Task AchieveQuestAsync(PlayerComponentBundle character, short questId)
        {
            var held = character.Quests.Values.Where(q => q.QuestId == questId).ToList();
            if (held.Count == 0)
            {
                await RunCurrentScriptStepAsync(character, QuestActionType.Achieve);
                return;
            }

            var quest = held.FirstOrDefault(q => q.ObjectivesCompletedOn == null && q.CompletedOn == null);
            if (quest == null)
            {
                return;
            }

            var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
            if (handler != null && await handler.ValidateAsync(character, quest))
            {
                await CompleteQuestAsync(character, quest);
            }
        }

        public bool TakesQuestItem(PlayerComponentBundle character, short vNum, QuestItemSource source, short? fromVNum = null) =>
            QuestItemObjectives(character, vNum, source, fromVNum).Any();

        public async Task<bool> CountQuestItemAsync(PlayerComponentBundle character, short vNum, short amount, QuestItemSource source,
            short? fromVNum = null)
        {
            if (QuestItemObjectives(character, vNum, source, fromVNum).FirstOrDefault() is not ({ } quest, { } objective))
            {
                return false;
            }

            var type = quest.Quest.QuestType;
            var required = quest.RequiredAmount(objective);
            var count = Math.Min(required, quest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId) + Math.Max((short)1, amount));
            quest.ObjectiveProgress[objective.QuestObjectiveId] = count;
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
                    .Where(o => o.ItemVNum(q.Quest.QuestType) == vNum
                        && (fromVNum is null || o.FirstData == fromVNum)
                        && q.ObjectiveProgress.GetValueOrDefault(o.QuestObjectiveId) < q.RequiredAmount(o))
                    .Select(o => (q, o)));

        public async Task GiveUpQuestAsync(PlayerComponentBundle character, int slot)
        {
            var entry = character.Quests.FirstOrDefault(q => q.Value.Slot == slot && q.Value.CompletedOn == null);
            if (entry.Value == null || !character.Quests.TryRemove(entry.Key, out var questToRemove))
            {
                return;
            }

            await character.SendPacketAsync(questToRemove.GenerateQstiPacket(false));
        }

        private async Task<bool> CheckScriptStateAsync(ScriptClientPacket packet, PlayerComponentBundle character)
        {
            int? scriptId;
            int? scriptStepId;
            switch (packet.Type)
            {
                case QuestActionType.Dialog:
                    scriptId = packet.FirstArgument;
                    scriptStepId = packet.SecondArgument;
                    break;
                case QuestActionType.Achieve:
                case QuestActionType.Validate:
                    scriptId = packet.SecondArgument;
                    scriptStepId = packet.ThirdArgument;
                    break;
                default:
                    return false;
            }

            if (scriptId == null || scriptStepId == null)
            {
                return false;
            }

            var current = character.Script;
            if (current == null || current.ScriptId != scriptId || current.ScriptStepId != scriptStepId)
            {
                return false;
            }

            return await IsValidScriptAsync(character, packet.Type, (int)scriptId, (int)scriptStepId);
        }

        private async Task<bool> IsValidScriptAsync(PlayerComponentBundle character, QuestActionType type, int scriptId, int scriptStepId)
        {
            var script = scripts.FirstOrDefault(s => (s.ScriptId == scriptId) && (s.ScriptStepId == scriptStepId));
            if (script == null)
            {
                return false;
            }

            return script.StepType switch
            {
                "q_complete" => await ValidateQuestAsync(character, script.Argument1 ?? 0),
                "quest" => await AddQuestAsync(character, type, script.Argument1 ?? 0, storyRetake: true),
                "q_pay" => await QPayAsync(character, script.Argument1 ?? 0),
                "time" => await TimeAsync(script.Argument1 ?? 0),
                "targetoff" => await TargetOffPacketAsync(script.Argument1 ?? 0, character),
                "web" => true,
                "talk" => true,
                "openwin" => true,
                "opendual" => true,
                "move" => true,
                "target" => true,
                "run" => true,
                _ => false,
            };
        }

        private async Task<bool> QPayAsync(PlayerComponentBundle character, short questId)
        {
            var charQuest = character.Quests.Values.Where(q => q.QuestId == questId)
                .OrderBy(q => q.CompletedOn != null).FirstOrDefault();
            return charQuest != null && (charQuest.CompletedOn != null || await PayAsync(character, charQuest));
        }

        public async Task ClaimQuestAsync(PlayerComponentBundle character, int slot)
        {
            var claimed = character.Quests.Values.FirstOrDefault(q => q.Slot == slot && q.CompletedOn == null
                && q.ObjectivesCompletedOn != null);
            if (claimed == null)
            {
                await RunCurrentScriptStepAsync(character, QuestActionType.Validate);
                return;
            }

            await PayAsync(character, claimed);
        }

        private async Task<bool> PayAsync(PlayerComponentBundle character, CharacterQuest charQuest)
        {
            var questId = charQuest.QuestId;
            if (!charQuest.AreObjectivesComplete())
            {
                return false;
            }

            // Claim the quest before awaiting reward application so a concurrent
            // qt spam can't pass the CompletedOn == null check twice.
            lock (charQuest)
            {
                if (charQuest.CompletedOn != null)
                {
                    return false;
                }
                charQuest.CompletedOn = clock.GetCurrentInstant();
            }

            await questRewardService.GiveAsync(character, charQuest);

            await gameEvents.RaiseAsync(new QuestCompletedEvent(character, charQuest));
            return true;
        }

        private bool IsStoryQuest(short questId) => scripts.Any(s =>
            string.Equals(s.StepType, "quest", System.StringComparison.OrdinalIgnoreCase) && s.Argument1 == questId);

        private bool HasQPayStep(short questId) => scripts.Any(s =>
            string.Equals(s.StepType, "q_pay", System.StringComparison.OrdinalIgnoreCase) && s.Argument1 == questId);

        private async Task<bool> TimeAsync(short delay)
        {
            await Task.Delay(TimeSpan.FromSeconds(delay), time);
            return true;
        }

        private async Task<bool> TargetOffPacketAsync(short questId, PlayerComponentBundle character)
        {
            if (questCatalog.GetQuest(questId) != null)
            {
                return await ValidateQuestAsync(character, questId);
            }

            logger.LogError(logLanguage[LogLanguageKey.QUEST_NOT_FOUND]);
            return false;
        }

        public Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId) =>
            AddQuestAsync(character, type, questId, storyRetake: false);

        // The story hands out some quests more than once, such as the talk with the coach after each lesson.
        private async Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId, bool storyRetake)
        {
            var charQues = character.Quests.OrderByDescending(s => s.Value.CompletedOn).FirstOrDefault(s => s.Value.QuestId == questId);
            if (!charQues.Equals(new KeyValuePair<Guid, CharacterQuest>()) &&
                !charQues.Value.Quest.IsRepeatable && !(storyRetake && charQues.Value.CompletedOn != null))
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
                logger.LogError(logLanguage[LogLanguageKey.QUEST_NOT_FOUND]);
                return true;
            }
            var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(questId).ToList() };
            GameObjectMapper.CopyTo(questDto, quest);

            if (quest.QuestType != QuestType.WinRaid && !IsStoryQuest(questId)
                && !CharacterQuest.HasFreeSlot(character.Quests.Values, quest.IsSecondary))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TooManyQuests));
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TooManyQuests));
                return false;
            }

            if (quest.LevelMin > character.Level)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelTooLow));
                return false;
            }

            if (quest.LevelMax < character.Level)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelTooHigh));
                return false;
            }

            if (quest.IsDaily && charQues.Value?.IsDoneAt(clock.GetCurrentInstant()) == true)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DailyQuestOncePerDay));
                return false;
            }

            var added = new CharacterQuest
            {
                CharacterId = character.VisualId,
                Id = Guid.NewGuid(),
                Quest = quest,
                QuestId = quest.QuestId,
                Slot = IsStoryQuest(quest.QuestId)
                    ? CharacterQuest.StorySlot
                    : CharacterQuest.FreeSlot(character.Quests.Values, quest.IsSecondary,
                        character.Quests.Values.Where(q => q.CompletedOn != null && q.Quest.NextQuestFor(character.Class) == quest.QuestId)
                            .OrderByDescending(q => q.CompletedOn).FirstOrDefault()?.Slot)
            };
            added.RollAmounts(random);
            character.Quests.TryAdd(added.Id, added);
            if (questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.QuestType)?.CompletesWhenTaken(quest) == true)
            {
                await character.SendPacketAsync(character.GenerateQuestPacket());
                await CompleteQuestAsync(character, added);
                return true;
            }

            await character.SendPacketAsync(character.GenerateQuestPacket(added));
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

        public async Task OnMonsterCapturedAsync(PlayerComponentBundle character, NpcMonsterDto mob)
        {
            foreach (var quest in character.Quests.Values.Where(q => q.ObjectivesCompletedOn is null && q.CompletedOn is null).ToList())
            {
                var handler = questTypeHandlers.FirstOrDefault(h => h.QuestType == quest.Quest.QuestType);
                if (handler != null && await handler.OnMonsterCapturedAsync(character, mob, quest))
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
                await gameEvents.RaiseAsync(new QuestCompletedEvent(character, quest));
            }
        }
    }
}
