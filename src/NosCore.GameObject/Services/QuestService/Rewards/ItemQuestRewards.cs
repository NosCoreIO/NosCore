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

// Grants one item rolled from the candidates the subclass names; Amount is its count.
public abstract class ItemQuestReward(IQuestItemRewardService items) : IQuestReward
{
    public abstract QuestRewardType Type { get; }

    protected abstract IEnumerable<short> Candidates(PlayerComponentBundle character, QuestRewardDto reward);

    // Null when none of the items suits the character.
    public IItemInstance? Roll(PlayerComponentBundle character, QuestRewardDto reward) =>
        items.Roll(character, reward, Candidates(character, reward).ToList());

    public Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, QuestRewardDto reward, IItemInstance item) =>
        items.GiveAsync(character, reward, item);

    // Reached only when the roll gave nothing.
    public Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) =>
        Task.FromResult<QuestRewardSlot?>(null);

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) => items.ChatLine(character, slot);

    public virtual QuestRewardSlot WindowSlot(QuestRewardSlot slot) => slot;

    protected static IEnumerable<short> AllData(QuestRewardDto reward) =>
        new int?[] { reward.Data, reward.SecondData, reward.ThirdData, reward.FourthData }
            .OfType<int>().Where(v => v > 0).Select(v => (short)v);
}

// Data to FourthData: the items one is rolled from.
[UsedImplicitly]
public sealed class EtcMainItemQuestReward(IQuestItemRewardService items) : ItemQuestReward(items)
{
    public override QuestRewardType Type => QuestRewardType.EtcMainItem;

    protected override IEnumerable<short> Candidates(PlayerComponentBundle character, QuestRewardDto reward) => AllData(reward);
}

// Data to FourthData: the items one is rolled from.
[UsedImplicitly]
public sealed class WearItemQuestReward(IQuestItemRewardService items) : ItemQuestReward(items)
{
    public override QuestRewardType Type => QuestRewardType.WearItem;

    protected override IEnumerable<short> Candidates(PlayerComponentBundle character, QuestRewardDto reward) => AllData(reward);
}

// Data to FourthData: the items one is rolled from, keeping those the character's class can use.
[UsedImplicitly]
public sealed class ClassItemQuestReward(IQuestItemRewardService items, IItemCatalog itemCatalog) : ItemQuestReward(items)
{
    public override QuestRewardType Type => QuestRewardType.ClassItem;

    protected override IEnumerable<short> Candidates(PlayerComponentBundle character, QuestRewardDto reward) =>
        AllData(reward).Where(vnum => itemCatalog.GetItem(vnum) is { } item
            && (item.Class == 0 || ((item.Class >> (byte)character.Class) & 1) == 1));

    // The quest window announces the chosen item as a plain one.
    public override QuestRewardSlot WindowSlot(QuestRewardSlot slot) => slot with { Type = QuestRewardType.WearItem };
}

// Data: the item.
[UsedImplicitly]
public sealed class ConsecutiveItemQuestReward(IQuestItemRewardService items) : ItemQuestReward(items)
{
    public override QuestRewardType Type => QuestRewardType.ConsecutiveItem;

    protected override IEnumerable<short> Candidates(PlayerComponentBundle character, QuestRewardDto reward) => [(short)reward.Data];
}
