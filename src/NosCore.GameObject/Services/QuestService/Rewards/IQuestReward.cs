//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public interface IQuestReward
{
    QuestRewardType Type { get; }

    // False for a marker row that grants nothing, so a quest holding only that has no prize.
    bool IsPrize => true;

    // Null when nothing was granted, which also keeps the reward out of the window.
    Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward);

    SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) => null;

    // The window prints a gold amount and an item with its count; every other reward shows only its icon.
    QuestRewardSlot WindowSlot(QuestRewardSlot slot) => slot with { Data = 0, Amount = 0 };
}
