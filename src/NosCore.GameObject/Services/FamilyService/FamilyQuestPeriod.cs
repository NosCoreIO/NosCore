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
