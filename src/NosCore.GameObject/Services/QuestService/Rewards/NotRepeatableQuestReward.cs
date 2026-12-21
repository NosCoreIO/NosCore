//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Rewards;

[UsedImplicitly]
public sealed class NotRepeatableQuestReward : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.NotRepeatable;

    public bool IsPrize => false;

    public Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) =>
        Task.FromResult<QuestRewardSlot?>(null);
}
