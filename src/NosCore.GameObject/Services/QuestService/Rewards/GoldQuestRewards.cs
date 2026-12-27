//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public abstract class GoldQuestReward(IQuestGoldService gold) : IQuestReward
{
    private const byte NumberArgument = 4;

    protected IQuestGoldService Gold => gold;

    public abstract QuestRewardType Type { get; }

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) =>
        new QuestRewardSlot(Type, 0, (int)await gold.PayAsync(character, Amount(character, quest, reward)));

    protected abstract long Amount(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward);

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        slot.Amount <= 0 ? null : character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardGold, NumberArgument, (long)slot.Amount);

    public QuestRewardSlot WindowSlot(QuestRewardSlot slot) => slot;
}

[UsedImplicitly]
public sealed class FixedGoldQuestReward(IQuestGoldService gold) : GoldQuestReward(gold)
{
    public override QuestRewardType Type => QuestRewardType.Gold;

    protected override long Amount(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) => reward.Amount;
}

// Amount: how many of the hunted monster's gold drops to roll.
[UsedImplicitly]
public sealed class GoldPerMonsterQuestReward(IQuestGoldService gold, INpcMonsterCatalog npcMonsters) : GoldQuestReward(gold)
{
    public override QuestRewardType Type => QuestRewardType.GoldPerMonster;

    protected override long Amount(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        // A quest without a hunted monster values its "monster" at the character's level.
        var monsterLevel = HuntedMonsters.Of(quest, npcMonsters).FirstOrDefault().Monster?.Level ?? character.Level;
        return Gold.Roll(monsterLevel, reward.Amount);
    }
}

// Amount: percent of the gold the kills would have dropped.
[UsedImplicitly]
public sealed class GoldPerKillQuestReward(IQuestGoldService gold, INpcMonsterCatalog npcMonsters) : GoldQuestReward(gold)
{
    public override QuestRewardType Type => QuestRewardType.GoldPerKill;

    protected override long Amount(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) =>
        HuntedMonsters.Percent(HuntedMonsters.Of(quest, npcMonsters).Sum(h => Gold.Roll(h.Monster.Level, h.Kills)), reward.Amount);
}
