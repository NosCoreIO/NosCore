//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.QuestService.Rewards;

// Data: the level whose experience bar the Amount percent is taken from, negative for the character's own.
[UsedImplicitly]
public sealed class ExperienceQuestReward(IExperienceProgressionService experienceProgression, IExperienceService experienceService)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.Experience;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        var level = reward.Data < 0 ? character.Level : reward.Data;
        await experienceProgression.AddExperienceAsync(character,
            HuntedMonsters.LevelPercent(experienceService.GetExperience((byte)level), reward.Amount), 0, 0, 0, 0);
        return new QuestRewardSlot(Type, reward.Data, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardExperience);
}

// Amount: how many times the hunted monster's experience.
[UsedImplicitly]
public sealed class ExperiencePerMonsterQuestReward(IExperienceProgressionService experienceProgression, INpcMonsterCatalog npcMonsters,
        ILogger<ExperiencePerMonsterQuestReward> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.ExperiencePerMonster;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        if (HuntedMonsters.Of(quest, npcMonsters).FirstOrDefault().Monster is not { } hunted)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.QUEST_EXPERIENCE_WITHOUT_MONSTER], quest.QuestId);
            return null;
        }

        await experienceProgression.AddExperienceAsync(character, (long)hunted.Xp * reward.Amount, 0, 0, 0, 0);
        return new QuestRewardSlot(Type, 0, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardExperience);
}

// Amount: percent of the experience the kills gave.
[UsedImplicitly]
public sealed class ExperiencePerKillQuestReward(IExperienceProgressionService experienceProgression, INpcMonsterCatalog npcMonsters)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.ExperiencePerKill;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        await experienceProgression.AddExperienceAsync(character,
            HuntedMonsters.Percent(HuntedMonsters.Of(quest, npcMonsters).Sum(h => (long)h.Monster.Xp * h.Kills), reward.Amount), 0, 0, 0, 0);
        return new QuestRewardSlot(Type, 0, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardExperience);
}

// Data: 0 pays Amount as is; otherwise the job level whose bar the Amount percent is taken from, negative for the character's own.
[UsedImplicitly]
public sealed class JobExperienceQuestReward(IExperienceProgressionService experienceProgression, IJobExperienceService jobExperienceService)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.JobExperience;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        var jobXp = reward.Data == 0
            ? reward.Amount
            : HuntedMonsters.LevelPercent(jobExperienceService.GetJobExperience(character.Class,
                (byte)(reward.Data < 0 ? character.JobLevel : reward.Data)), reward.Amount);
        await experienceProgression.AddExperienceAsync(character, 0, jobXp, 0, 0, 0);
        return new QuestRewardSlot(Type, reward.Data, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardJobExperience);
}

// Amount: percent of the job experience the kills gave.
[UsedImplicitly]
public sealed class JobExperiencePerKillQuestReward(IExperienceProgressionService experienceProgression, INpcMonsterCatalog npcMonsters)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.JobExperiencePerKill;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        await experienceProgression.AddExperienceAsync(character, 0,
            HuntedMonsters.Percent(HuntedMonsters.Of(quest, npcMonsters).Sum(h => (long)h.Monster.JobXp * h.Kills), reward.Amount), 0, 0, 0);
        return new QuestRewardSlot(Type, 0, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardJobExperience);
}

// Data: the hero level whose bar the Amount percent is taken from, negative for the character's own.
[UsedImplicitly]
public sealed class HeroExperienceQuestReward(IExperienceProgressionService experienceProgression, IHeroExperienceService heroExperienceService)
    : IQuestReward
{
    public QuestRewardType Type => QuestRewardType.HeroExperience;

    public async Task<QuestRewardSlot?> GiveAsync(PlayerComponentBundle character, CharacterQuest quest, QuestRewardDto reward)
    {
        var heroLevel = reward.Data < 0 ? character.HeroLevel : reward.Data;
        if (heroLevel <= 0)
        {
            return null;
        }

        await experienceProgression.AddExperienceAsync(character, 0, 0,
            HuntedMonsters.LevelPercent(heroExperienceService.GetHeroExperience((byte)heroLevel), reward.Amount), 0, 0);
        return new QuestRewardSlot(Type, reward.Data, reward.Amount);
    }

    public SayiPacket? ChatLine(PlayerComponentBundle character, QuestRewardSlot slot) =>
        character.GenerateSayi(SayColorType.Yellow, Game18NConstString.QuestRewardChampionExperience);
}
