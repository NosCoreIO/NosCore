//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService.Rewards;

[UsedImplicitly]
public sealed class ReputationQuestReward(IPenaltyService penaltyService) : IQuestReward
{
    private const byte NumberArgument = 4;

    public QuestRewardType Type => QuestRewardType.Reputation;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward) =>
        new QuestRewardSlot(Type, 0, await character.GainReputationAsync(penaltyService, reward.Amount) ? reward.Amount : 0);

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardReputation, NumberArgument, (long)slot.Amount);
}
