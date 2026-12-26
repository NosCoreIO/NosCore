//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterRankingService;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyQuestPeriod
    {
        private static Instant? StartOf(FamilyQuestDto quest, Instant now) => quest switch
        {
            { ResetsDaily: true } => FamilyDay.StartOf(now),
            { Objective: FamilyQuestObjective.MonthlyExperienceRanking or FamilyQuestObjective.MonthlyAngelRanking
                or FamilyQuestObjective.MonthlyDemonRanking } => RankingMonth.StartOf(now),
            _ => null
        };

        // Only a finished mission starts again with its day or month; an unfinished one keeps its count.
        public static bool HasExpired(FamilyQuestDto quest, FamilyQuestProgressDto progress, Instant now) =>
            progress.CompletedAt < StartOf(quest, now);

        public static bool IsOver(FamilyQuestDto quest, FamilyQuestProgressDto progress, Instant earnedAt) =>
            progress.ProgressedAt is { } progressedAt && StartOf(quest, progressedAt) > earnedAt;

        // The client shows every quest left out as one the family is too low for, or whose previous achievement is missing.
        public static void LoadQuests(this Family family, IEnumerable<FamilyQuestDto> quests, IEnumerable<FamilyQuestProgressDto> progress, Instant now)
        {
            var rows = progress.ToDictionary(s => s.QuestId);
            family.Quests = quests
                .Where(quest => rows.ContainsKey(quest.QuestId) || (family.FamilyLevel >= quest.FamilyLevelMinimum
                    && (quest.PreviousQuestId is not { } previous || rows.GetValueOrDefault(previous)?.CompletedAt != null)))
                .OrderBy(quest => quest.QuestId)
                .Select(quest => new FamilyQuestStatus(quest, rows.TryGetValue(quest.QuestId, out var row)
                    ? Current(quest, row, now)
                    : NotStarted(family, quest, rows)))
                .ToList();
        }

        // A counted chain goes on from where the achievement before it stopped.
        private static FamilyQuestProgressDto NotStarted(Family family, FamilyQuestDto quest, Dictionary<short, FamilyQuestProgressDto> rows) => new()
        {
            FamilyId = family.FamilyId,
            QuestId = quest.QuestId,
            Progress = quest.PreviousQuestId is { } previous && quest.Objective != FamilyQuestObjective.FamilyLevel
                ? rows.GetValueOrDefault(previous)?.Progress ?? 0
                : 0
        };

        public static bool RestartMissions(this Family family, Instant now)
        {
            if (!family.Quests.Any(s => HasExpired(s.Quest, s.Progress, now)))
            {
                return false;
            }

            family.Quests = family.Quests.Select(s => s with { Progress = Current(s.Quest, s.Progress, now) }).ToList();
            return true;
        }

        public static FamilyQuestProgressDto Current(FamilyQuestDto quest, FamilyQuestProgressDto progress, Instant now) =>
            HasExpired(quest, progress, now)
                ? new FamilyQuestProgressDto
                {
                    FamilyQuestProgressId = progress.FamilyQuestProgressId,
                    FamilyId = progress.FamilyId,
                    QuestId = progress.QuestId,
                    TotalCompletions = progress.TotalCompletions,
                    ProgressedAt = progress.ProgressedAt
                }
                : progress;
    }
}
