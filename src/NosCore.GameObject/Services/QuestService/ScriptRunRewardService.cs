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
    public class ScriptRunRewardService(IItemDeliveryService itemDelivery, List<ScriptRunRewardDto> rewards, ISkillService skillService,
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

            var lines = _byStep[runStep.Id].OrderBy(r => r.Order).ToArray();
            var items = lines.Where(r => r.ItemVNum != null)
                .Select(r => itemGenerationService.Create(r.ItemVNum ?? 0, r.Amount, r.Rare, r.Upgrade)).ToArray();
            if (!itemDelivery.CanOfferAll(character, items))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return;
            }

            // Raising only lower levels and skipping known skills lets an interrupted run resume.
            foreach (var reward in lines)
            {
                if (reward.Level is { } level && character.Level < level)
                {
                    await progression.SetLevelAsync(character, level);
                }

                // These are Adventurer job levels: a class starts again at 1, and its own quests raise it from there.
                if (reward.JobLevel is { } jobLevel && character.Class == CharacterClassType.Adventurer)
                {
                    if (character.JobLevel < jobLevel)
                    {
                        await progression.SetJobLevelAsync(character, jobLevel);
                    }
                    else
                    {
                        // A failed announcement can leave the level saved without its skills.
                        await skillService.LearnAdventurerSkillsAsync(character, announce: true);
                    }
                }

                if (reward.SkillVNum is { } skill && !character.Skills.ContainsKey(skill) && !await skillService.GrantAsync(character, skill))
                {
                    return;
                }
            }

            if (!HasUnpaidRewards(character, runStep))
            {
                return;
            }

            // Place every item and record the payment without waiting on the connection in between.
            if (itemDelivery.TryOfferAll(character, items) is not { } slots)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return;
            }

            character.RewardedScriptRunId = runStep.Id;
            var changes = slots.GroupBy(s => s.ItemInstance.ItemVNum).ToDictionary(g => g.Key);
            foreach (var reward in lines)
            {
                if (reward.ItemVNum is { } vnum && changes.Remove(vnum, out var updated))
                {
                    await character.SendPacketsAsync(updated.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
                }

                if (reward.Line is { } message)
                {
                    await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, message));
                }

                if (reward.Notice is { } notice)
                {
                    await character.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = notice });
                }
            }

            if (lines.Any(r => r.SkillVNum != null))
            {
                await skillService.SendSkillBarAsync(character);
            }
        }
    }
}
