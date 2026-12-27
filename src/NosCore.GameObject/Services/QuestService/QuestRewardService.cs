//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.QuestService.Rewards;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService;

public class QuestRewardService(List<QuestRewardDto> questRewards, List<QuestQuestRewardDto> questQuestRewards,
        IEnumerable<IQuestReward> rewardTypes, IItemDeliveryService itemDelivery, ILogger<QuestRewardService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : IQuestRewardService
{
    private const int WindowSlots = 4;

    private readonly Dictionary<QuestRewardType, IQuestReward> _rewardTypes = rewardTypes.ToDictionary(r => r.Type);

    public bool HasRewards(short questId) =>
        RewardsOf(questId).Any(r => !_rewardTypes.TryGetValue(r.RewardType, out var type) || type.IsPrize);

    public async Task<bool> GiveAsync(PlayerComponentBundle character, CharacterQuest quest)
    {
        var questId = quest.QuestId;
        var prizes = new List<(IQuestReward Type, QuestRewardDto Reward, IReadOnlyList<IItemInstance> Choices)>();
        IEnumerable<IItemInstance[]> draws = [[]];
        foreach (var reward in RewardsOf(questId))
        {
            if (!_rewardTypes.TryGetValue(reward.RewardType, out var type))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.QUEST_REWARD_TYPE_UNSUPPORTED], reward.QuestRewardId, reward.RewardType);
                continue;
            }

            var choices = (type as ItemQuestReward)?.Choices(character, reward) ?? [];
            prizes.Add((type, reward, choices));
            if (choices.Count > 0)
            {
                // One item per prize, together with all the other prizes in the same bag.
                draws = draws.SelectMany(draw => choices.Select(item => (IItemInstance[])[.. draw, item]));
            }
        }

        if (!await itemDelivery.HasRoomForEveryDrawAsync(character, draws.ToArray()))
        {
            return false;
        }

        var slots = new List<(IQuestReward Type, QuestRewardSlot Slot)>();
        foreach (var (type, reward, choices) in prizes)
        {
            var given = type is ItemQuestReward items && choices.Count > 0
                ? await items.GiveAsync(character, reward, choices)
                : await type.GiveAsync(character, quest, reward);
            if (given is { } slot)
            {
                slots.Add((type, slot));
                if (type.ChatLine(character, slot) is { } line)
                {
                    await character.SendPacketAsync(line);
                }
            }
        }

        if (slots.Count == 0)
        {
            return true;
        }

        var window = new QrPacket { QuestId = questId };
        for (var i = 0; i < Math.Min(slots.Count, WindowSlots); i++)
        {
            var (type, data, amount) = slots[i].Type.WindowSlot(slots[i].Slot);
            switch (i)
            {
                case 0: (window.Reward1Type, window.Reward1Data, window.Reward1Amount) = (type, data, amount); break;
                case 1: (window.Reward2Type, window.Reward2Data, window.Reward2Amount) = (type, data, amount); break;
                case 2: (window.Reward3Type, window.Reward3Data, window.Reward3Amount) = (type, data, amount); break;
                default: (window.Reward4Type, window.Reward4Data, window.Reward4Amount) = (type, data, amount); break;
            }
        }

        await character.SendPacketAsync(window);
        return true;
    }

    private IEnumerable<QuestRewardDto> RewardsOf(short questId) =>
        questQuestRewards.Where(l => l.QuestId == questId).OrderBy(l => l.Position)
            .Select(l => questRewards.FirstOrDefault(r => r.QuestRewardId == l.QuestRewardId))
            .OfType<QuestRewardDto>();
}
