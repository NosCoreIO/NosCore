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
using NosCore.GameObject.Services.ExperienceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService.Rewards;

// Data: the level the character is raised to; a higher level is kept.
[UsedImplicitly]
public sealed class LevelQuestReward(IExperienceProgressionService progression) : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.Level;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        if (character.Level < reward.Data)
        {
            await progression.SetLevelAsync(character, (byte)reward.Data);
        }

        return new QuestRewardSlot(Type, reward.Data, reward.SecondData ?? 0);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardLevelUp);
}

// Data: the level, SecondData: the job level the character is raised to; higher ones are kept.
[UsedImplicitly]
public sealed class LevelAndJobLevelQuestReward(IExperienceProgressionService progression) : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.LevelAndJobLevel;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        if (character.Level < reward.Data)
        {
            await progression.SetLevelAsync(character, (byte)reward.Data);
        }

        if (reward.SecondData is { } jobLevel && character.JobLevel < jobLevel)
        {
            await progression.SetJobLevelAsync(character, (byte)jobLevel);
        }

        return new QuestRewardSlot(Type, reward.Data, reward.SecondData ?? 0);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardLevelJobLevelUp);
}
