//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public interface IQuestItemRewardService
{
    IItemInstance? Roll(PlayerComponentBundle character, QuestRewardDto reward, List<short> candidates);

    Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, QuestRewardDto reward, IItemInstance item);
}

public class QuestItemRewardService(IItemDeliveryService itemDelivery, IItemCatalog itemCatalog, IItemGenerationService itemGenerationService,
        IRandomProvider random, ILogger<QuestItemRewardService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : IQuestItemRewardService
{
    private const byte ItemArgument = 2;

    public IItemInstance? Roll(PlayerComponentBundle character, QuestRewardDto reward, List<short> candidates)
    {
        if (candidates.Count == 0)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.QUEST_REWARD_NO_CLASS_ITEM], reward.QuestRewardId, character.Class);
            return null;
        }

        var vnum = candidates[random.Next(0, candidates.Count)];
        return itemGenerationService.Create(vnum, (short)Math.Max(1, reward.Amount), (sbyte)reward.Rarity);
    }

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, QuestRewardDto reward, IItemInstance item)
    {
        var slot = new QuestRewardSlot(reward.RewardType, item.ItemVNum, item.Amount);
        await itemDelivery.GiveAsync(character, item, ChatLine(character, slot));
        return slot;
    }

    private SayiPacket ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        itemCatalog.GetItem((short)slot.Data) is { ItemType: ItemType.Specialist }
            ? character.GenerateSayi(SayColorType.Red, Game18NConstString.ReceivedSpecialistCard)
            : character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardItem, ItemArgument, slot.Data.ToString(), (long)slot.Amount);
}
