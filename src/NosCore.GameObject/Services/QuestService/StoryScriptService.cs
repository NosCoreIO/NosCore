//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Services.QuestService
{
    // The story the character follows step by step: chapters, the step the client reports, and the
    // chapters NPCs offer. Quests a step hands out or checks go through the quest service.
    public class StoryScriptService(List<ScriptDto> scripts, List<ScriptOfferDto> scriptOffers,
            IOptions<WorldConfiguration> worldConfiguration, IQuestCatalog questCatalog, ILogger<StoryScriptService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IQuestService questService,
            IScriptRunRewardService scriptRunRewardService, IMapSpotCatalog mapSpots, IMinilandRegistry minilandRegistry,
            ISessionRegistry sessionRegistry, IMapChangeService mapChangeService)
        : IStoryScriptService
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

            if (character.Script == null
                && worldConfiguration.Value.StartingStories.GetValueOrDefault(character.Class.ToString()) is { } start)
            {
                await StartStoryAsync(character, start);
                return;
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

        private async Task StartStoryAsync(PlayerComponentBundle character, StartingStory start)
        {
            foreach (var questId in start.Quests)
            {
                await questService.AddQuestAsync(character, QuestActionType.Achieve, questId);
            }

            if (scripts.Where(s => s.ScriptId == start.Chapter).MinBy(s => s.ScriptStepId) is { } firstStep)
            {
                await StartScriptStepAsync(character, firstStep);
            }
        }

        // The client reports each run step it plays as "script 1 <run>": a run hands over its rewards, and one with
        // a destination asks to teleport there, or goes straight to the player's own Miniland.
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

            if (mapSpots.Find(MapSpotType.MinilandArrival)?.MapId == mapId)
            {
                await EnterMinilandAsync(character.CharacterId, x, y);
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

        private async Task EnterMinilandAsync(long characterId, short x, short y)
        {
            if (sessionRegistry.GetSessionByCharacterId(characterId) is { } session
                && minilandRegistry.GetByCharacterId(characterId) is { } miniland)
            {
                await mapChangeService.ChangeMapInstanceAsync(session, miniland.MapInstanceId, x, y);
            }
        }

        private async Task PointAtOfferAsync(PlayerComponentBundle character, ScriptOfferDto offer)
        {
            await character.SendPacketAsync(offer.GenerateQnpcPacket(taken: false));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ClickButtonToSearachNewQuests));
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ClickButtonToSearachNewQuests));
        }

        public async Task<bool> CheckScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId)
        {
            if (scriptOffers.FirstOrDefault(o => o.ScriptId == scriptId && o.NpcVNum == npcVNum) is not { } offer)
            {
                return false;
            }

            var chapter = character.Script?.ScriptId;
            if (chapter > offer.RequiredScriptId)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AlreadyAMainQuest));
                return false;
            }

            if (chapter != offer.RequiredScriptId)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CompletePreviousQuest));
                return false;
            }

            if (character.Level < offer.LevelMinimum)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelTooLowToContinue));
                return false;
            }

            return true;
        }

        public async Task<bool> TakeScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId)
        {
            var offer = FindScriptOffer(character, npcVNum, scriptId);
            var current = character.Script;
            if (offer == null || current == null)
            {
                return false;
            }

            if (HasLaterStep(current))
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

        private bool HasLaterStep(ScriptDto step) =>
            scripts.Any(s => s.ScriptId == step.ScriptId && s.ScriptStepId > step.ScriptStepId);

        // The client reports the closed step itself right after, so the next chapter's offer is left to that report
        // or it would be announced twice.
        public Task CloseTalkAsync(PlayerComponentBundle character) =>
            character.Script is { } step && HasLaterStep(step)
                ? RunScriptAsync(character, new ScriptClientPacket
                {
                    Type = QuestActionType.Dialog,
                    FirstArgument = step.ScriptId,
                    SecondArgument = step.ScriptStepId,
                })
                : Task.CompletedTask;

        private async Task StartScriptStepAsync(PlayerComponentBundle character, ScriptDto nextScript)
        {
            character.Script = nextScript;
            await character.SendPacketAsync(new ScriptPacket()
            {
                ScriptId = nextScript.ScriptId,
                ScriptStepId = nextScript.ScriptStepId
            });
        }

        public async Task ResumeAsync(PlayerComponentBundle character)
        {
            if (character.Script is not { } step)
            {
                return;
            }

            await questService.PayPassedStoryQuestsAsync(character);
            var awaited = step.StepType == "q_complete" ? character.Quests.Values.Where(q => q.QuestId == step.Argument1).ToList() : [];
            if (awaited.Count > 0 && awaited.All(q => q.CompletedOn != null))
            {
                await RunCurrentScriptStepAsync(character, QuestActionType.Validate);
                return;
            }

            await StartScriptStepAsync(character, step);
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
                "q_complete" => await questService.ValidateQuestAsync(character, script.Argument1 ?? 0),
                "quest" => await questService.AddStoryQuestAsync(character, type, script.Argument1 ?? 0),
                "q_pay" => await questService.PayQuestAsync(character, script.Argument1 ?? 0),
                // The client waits out the seconds before it answers.
                "time" => true,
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

        private async Task<bool> TargetOffPacketAsync(short questId, PlayerComponentBundle character)
        {
            if (questCatalog.GetQuest(questId) != null)
            {
                return await questService.ValidateQuestAsync(character, questId);
            }

            logger.LogError(logLanguage[LogLanguageKey.QUEST_NOT_FOUND], questId);
            return false;
        }

        public async Task AchieveAsync(PlayerComponentBundle character, short questId)
        {
            if (!await questService.AchieveQuestAsync(character, questId))
            {
                await RunCurrentScriptStepAsync(character, QuestActionType.Achieve);
            }
        }

        public async Task ClaimAsync(PlayerComponentBundle character, int slot)
        {
            if (!await questService.ClaimQuestAsync(character, slot))
            {
                await RunCurrentScriptStepAsync(character, QuestActionType.Validate);
            }
        }
    }
}
