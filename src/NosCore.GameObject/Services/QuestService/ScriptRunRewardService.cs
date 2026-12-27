//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public class ScriptRunRewardService(IInventoryService inventoryService, IItemDeliveryService itemDelivery, List<ScriptRunRewardDto> rewards, ISkillService skillService,
        IItemGenerationService itemGenerationService, IExperienceProgressionService progression) : IScriptRunRewardService
    {
        private readonly ILookup<System.Guid, ScriptRunRewardDto> _byStep = rewards.ToLookup(r => r.ScriptId);

        public bool HasUnpaidRewards(PlayerComponentBundle character, ScriptDto runStep) =>
            _byStep.Contains(runStep.Id) && character.RewardedScriptRunId != runStep.Id;

        public async Task GiveAsync(PlayerComponentBundle character, ScriptDto runStep)
        {
            if (!HasUnpaidRewards(character, runStep))
            {
                return;
            }

            // Nothing is handed over until every item fits, so a run is paid whole or can be reported again.
            var items = _byStep[runStep.Id].Where(r => r.ItemVNum != null)
                .Select(r => itemGenerationService.Create(r.ItemVNum ?? 0, r.Amount)).ToArray();
            if (!inventoryService.HasRoomFor(character, items))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return;
            }

            character.RewardedScriptRunId = runStep.Id;
            var skillLearnt = false;
            foreach (var reward in _byStep[runStep.Id].OrderBy(r => r.Order))
            {
                if (reward.Level is { } level && character.Level < level)
                {
                    await progression.SetLevelAsync(character, level);
                }

                // These are Adventurer job levels: a class starts again at 1, and its own quests raise it from there.
                if (reward.JobLevel is { } jobLevel && character.Class == CharacterClassType.Adventurer && character.JobLevel < jobLevel)
                {
                    await progression.SetJobLevelAsync(character, jobLevel);
                }

                if (reward.SkillVNum is { } skill)
                {
                    skillLearnt |= await skillService.GrantAsync(character, skill);
                }

                var line = reward.Line is { } message ? character.GenerateSayi(SayColorType.Yellow, message) : null;
                if (reward.ItemVNum is { } vnum)
                {
                    await itemDelivery.GiveAsync(character, itemGenerationService.Create(vnum, reward.Amount, reward.Rare, reward.Upgrade), line);
                }
                else if (line != null)
                {
                    await character.SendPacketAsync(line);
                }

                if (reward.Notice is { } notice)
                {
                    await character.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = notice });
                }
            }

            if (skillLearnt)
            {
                await skillService.SendSkillBarAsync(character);
            }
        }
    }
}
