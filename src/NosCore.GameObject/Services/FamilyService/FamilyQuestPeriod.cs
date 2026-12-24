//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyQuestPeriod
    {
        // Only a finished mission starts again with the family's day; an unfinished one keeps its count.
        public static bool HasExpired(FamilyQuestDto quest, FamilyQuestProgressDto progress, Instant now) =>
            quest.ResetsDaily && progress.CompletedAt is { } completedAt && completedAt < FamilyDay.StartOf(now);

        public static bool IsOver(FamilyQuestDto quest, FamilyQuestProgressDto progress, Instant earnedAt) =>
            quest.ResetsDaily && progress.ProgressedAt is { } progressedAt && FamilyDay.StartOf(progressedAt) > earnedAt;

        public static bool RestartDailyMissions(this Family family, Instant now)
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
