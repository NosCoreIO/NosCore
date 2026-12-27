//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using FactionType = NosCore.Packets.Enumerations.FactionType;
using FamilyQuestKind = NosCore.Packets.Enumerations.FamilyQuestKind;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    // Runs on the master: members of one family earn from any channel, so the family row is
    // re-read and written under one lock. The change is announced from here once it is saved. What was
    // earned may arrive much later, so it counts for the day it was earned on.
    public class FamilyProgressionService(IDao<FamilyDto, long> familyDao,
        IDao<FamilyCharacterDto, long> familyCharacterDao, IDao<FamilyQuestProgressDto, long> familyQuestProgressDao,
        IDao<FamilyQuestContributionDto, long> familyQuestContributionDao,
        List<FamilyQuestDto> familyQuests, IFamilyExperienceService familyExperienceService,
        IDaoTransactionScope daoTransactionScope, IFamilyLogService familyLogService,
        IPubSubHub pubSubHub, IHandledReportService handledReports) : IFamilyProgressionService
    {
        private const int MissionContributionExperience = 200;
        private static readonly Duration LateReportsWindow = Duration.FromMinutes(5);

        public async Task<FamilyExperienceGain?> AddExperienceAsync(long familyId, long characterId, string characterName,
            int experience, Occurrence earned)
        {
            var gain = await StoreAsync(familyId, earned, () => AddMemberExperienceAsync(familyId, characterId, experience, earned.At));
            if (gain != null)
            {
                await familyLogService.AddAsync(familyId, FamilyLogType.FamilyXp, characterName, experience);
                await AnnounceAsync(familyId, gain);
            }

            return gain;
        }

        public async Task<FamilyExperienceGain?> AdvanceQuestsAsync(long familyId, long? characterId,
            FamilyQuestObjective objective, int amount, int? parameter, Occurrence earned)
        {
            var gain = await StoreAsync(familyId, earned, () => AdvanceAsync(familyId, characterId, objective, amount, parameter, earned.At));
            if (gain != null)
            {
                await AnnounceAsync(familyId, gain);
            }

            return gain;
        }

        public async Task<FamilyExperienceGain?> AdvanceMembersQuestsAsync(long familyId, IReadOnlyList<long> characterIds,
            FamilyQuestObjective objective, int? parameter, Occurrence earned)
        {
            var gain = await StoreAsync(familyId, earned, () => AdvanceMembersAsync(familyId, characterIds, objective, parameter, earned.At));
            if (gain != null)
            {
                await AnnounceAsync(familyId, gain);
            }

            return gain;
        }

        public async Task CloseRankingMonthIfDueAsync(Instant now)
        {
            var month = RankingMonth.StartOf(now);
            if (now < month + LateReportsWindow)
            {
                return;
            }

            List<(long FamilyId, FamilyExperienceGain Gain)> winners;
            using (await FamilyRowLock.Instance.AcquireAsync())
            {
                if (await familyDao.Where(s => s.RankingClosedAt >= month).AnyAsync())
                {
                    return;
                }

                await using var transaction = daoTransactionScope.Begin();
                winners = await CloseRankingMonthAsync((await familyDao.LoadAllAsync()).ToList(), now);
                await transaction.CommitAsync();
            }

            foreach (var (familyId, gain) in winners)
            {
                await AnnounceAsync(familyId, gain);
            }
        }

        private async Task<List<(long FamilyId, FamilyExperienceGain Gain)>> CloseRankingMonthAsync(List<FamilyDto> families, Instant now)
        {
            foreach (var family in families)
            {
                family.CloseLastMonth(now);
            }

            var first = First(families, s => s.LastMonthExperience);
            var firstAngels = First(families.Where(s => s.FamilyFaction == FactionType.Angel), s => s.LastMonthPvpPoints);
            var firstDemons = First(families.Where(s => s.FamilyFaction == FactionType.Demon), s => s.LastMonthPvpPoints);
            var winners = new List<(long, FamilyExperienceGain)>();
            foreach (var family in families)
            {
                List<FamilyQuestObjective> won = [];
                if (first.Contains(family))
                {
                    won.Add(FamilyQuestObjective.MonthlyExperienceRanking);
                }

                if (firstAngels.Contains(family))
                {
                    won.Add(FamilyQuestObjective.MonthlyAngelRanking);
                }

                if (firstDemons.Contains(family))
                {
                    won.Add(FamilyQuestObjective.MonthlyDemonRanking);
                }

                family.ExperienceLeadMonths = first.Contains(family) ? family.ExperienceLeadMonths + 1 : 0;
                family.PvpLeadMonths = firstAngels.Contains(family) || firstDemons.Contains(family) ? family.PvpLeadMonths + 1 : 0;
                var progress = new Progress(family, won.Count == 0 ? [] : await LoadQuestsAsync(family.FamilyId), [], null, now);
                Gain(progress, won.Sum(objective => Advance(progress, objective, 1, null)));
                var gain = await SaveAsync(progress, null);
                if (progress.Completed.Count > 0)
                {
                    winners.Add((family.FamilyId, gain));
                }
            }

            return winners;
        }

        // Families that share the best result share the first place, as in the ranking window.
        private static HashSet<FamilyDto> First(IEnumerable<FamilyDto> families, Func<FamilyDto, int> earned) =>
            families.Where(s => earned(s) > 0).GroupBy(earned).MaxBy(s => s.Key)?.ToHashSet() ?? [];

        private async Task AnnounceAsync(long familyId, FamilyExperienceGain gain)
        {
            foreach (var questId in gain.CompletedQuestIds)
            {
                if (familyQuests.Any(s => s.QuestId == questId && s.Kind == FamilyQuestKind.Mission))
                {
                    await familyLogService.AddAsync(familyId, FamilyLogType.MissionCompleted, questId);
                }
            }

            if (gain.LeveledUp)
            {
                await familyLogService.AddAsync(familyId, FamilyLogType.FamilyLevelUp, gain.FamilyLevel);
            }

            var unlocked = familyQuests.Where(s => s.Kind == FamilyQuestKind.Achievement && gain.CompletedQuestIds.Contains(s.QuestId))
                .Select(s => s.NameItemVNum).ToList();
            await pubSubHub.AnnounceAsync(new FamilyChangedData
            {
                FamilyId = familyId,
                ReachedFamilyLevel = gain.LeveledUp ? gain.FamilyLevel : null,
                UnlockedAchievements = unlocked,
                FamilyName = unlocked.Count == 0 ? null : (await familyDao.FirstOrDefaultAsync(s => s.FamilyId == familyId))?.Name,
                Contributions = [.. gain.Contributions]
            });
        }

        private async Task<FamilyExperienceGain?> StoreAsync(long familyId, Occurrence earned,
            Func<Task<FamilyExperienceGain?>> gainAsync)
        {
            using (await FamilyRowLock.Instance.AcquireAsync())
            {
                await using var transaction = daoTransactionScope.Begin();
                if (await handledReports.TryBeginAsync(earned))
                {
                    var gain = await gainAsync();
                    if (gain != null)
                    {
                        await transaction.CommitAsync();
                    }

                    return gain;
                }
            }

            // Stored by a master that stopped before it was done, maybe before it told the channels.
            await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = familyId });
            return null;
        }

        private async Task<FamilyExperienceGain?> AddMemberExperienceAsync(long familyId, long characterId, int experience, Instant earnedAt)
        {
            var membership = await familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId);
            var family = membership?.FamilyId == familyId
                ? await familyDao.FirstOrDefaultAsync(s => s.FamilyId == familyId)
                : null;
            if (membership == null || family == null || experience <= 0)
            {
                return null;
            }

            membership.Experience += experience;
            var progress = new Progress(family, await LoadQuestsAsync(familyId), [], null, earnedAt);
            Gain(progress, experience);
            return await SaveAsync(progress, membership);
        }

        private async Task<FamilyExperienceGain?> AdvanceMembersAsync(long familyId, IReadOnlyList<long> characterIds,
            FamilyQuestObjective objective, int? parameter, Instant earnedAt)
        {
            FamilyExperienceGain? total = null;
            foreach (var characterId in characterIds)
            {
                if (await AdvanceAsync(familyId, characterId, objective, 1, parameter, earnedAt) is not { } gain)
                {
                    continue;
                }

                total = new FamilyExperienceGain(gain.FamilyLevel, gain.LeveledUp || total?.LeveledUp == true)
                {
                    CompletedQuestIds = [.. total?.CompletedQuestIds ?? [], .. gain.CompletedQuestIds],
                    Contributions = [.. total?.Contributions ?? [], .. gain.Contributions]
                };
            }

            return total;
        }

        private async Task<FamilyExperienceGain?> AdvanceAsync(long familyId, long? characterId,
            FamilyQuestObjective objective, int amount, int? parameter, Instant earnedAt)
        {
            var family = await familyDao.FirstOrDefaultAsync(s => s.FamilyId == familyId);
            if (family == null || amount <= 0)
            {
                return null;
            }

            var contributions = characterId is { } id
                ? (await familyQuestContributionDao.Where(s => s.FamilyId == familyId && s.CharacterId == id).ToListAsync()).ToDictionary(s => s.QuestId)
                : [];
            var progress = new Progress(family, await LoadQuestsAsync(familyId), contributions, characterId, earnedAt);
            if (objective == FamilyQuestObjective.GlacernonEnemy)
            {
                family.CountForMonth(earnedAt, 0, amount);
            }

            Gain(progress, Advance(progress, objective, amount, parameter));
            return await SaveAsync(progress, await RewardMemberAsync(progress));
        }

        private async Task<FamilyCharacterDto?> RewardMemberAsync(Progress progress)
        {
            if (progress.CharacterId is not { } characterId || progress.NewContributions.Count == 0)
            {
                return null;
            }

            var membership = await familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId && s.FamilyId == progress.Family.FamilyId);
            if (membership != null)
            {
                progress.MemberExperience = progress.NewContributions.Count * MissionContributionExperience;
                membership.Experience += progress.MemberExperience;
            }

            return membership;
        }

        private async Task<Dictionary<short, FamilyQuestProgressDto>> LoadQuestsAsync(long familyId) =>
            (await familyQuestProgressDao.Where(s => s.FamilyId == familyId).ToListAsync()).ToDictionary(s => s.QuestId);

        private void Gain(Progress progress, int experience)
        {
            var family = progress.Family;
            while (experience > 0)
            {
                var level = family.FamilyLevel;
                family.FamilyExperience += experience;
                family.CountForMonth(progress.Now, experience, 0);
                // The curve has no row past the last level, so the family stops there with a full bar.
                while (familyExperienceService.GetFamilyExperience((byte)(family.FamilyLevel + 1)) != uint.MaxValue
                    && family.FamilyExperience >= familyExperienceService.GetFamilyExperience(family.FamilyLevel))
                {
                    family.FamilyExperience -= (int)familyExperienceService.GetFamilyExperience(family.FamilyLevel);
                    family.FamilyLevel++;
                }

                experience = family.FamilyLevel > level ? Advance(progress, FamilyQuestObjective.FamilyLevel, 0, null) : 0;
            }
        }

        // Quests are walked in id order, which is also the order of each chain, so an achievement
        // unlocked here opens the next one in the same pass. A counted chain carries its count on:
        // the next achievement starts where the previous one stopped.
        // A parameter (a raid, for instance) only advances the quests that name the same one.
        private int Advance(Progress progress, FamilyQuestObjective objective, int amount, int? parameter)
        {
            var experience = 0;
            foreach (var quest in familyQuests
                         .Where(s => s.Objective == objective && (parameter == null || s.Parameter == parameter))
                         .OrderBy(s => s.QuestId))
            {
                progress.Quests.TryGetValue(quest.QuestId, out var row);
                if (row != null && FamilyQuestPeriod.IsOver(quest, row, progress.Now))
                {
                    continue;
                }

                if (row != null && FamilyQuestPeriod.HasExpired(quest, row, progress.Now))
                {
                    row = FamilyQuestPeriod.Current(quest, row, progress.Now);
                    progress.Quests[quest.QuestId] = row;
                }

                var previous = quest.PreviousQuestId is { } previousId ? progress.Quests.GetValueOrDefault(previousId) : null;
                if (progress.Family.FamilyLevel < quest.FamilyLevelMinimum
                    || (quest.PreviousQuestId != null && previous?.CompletedAt == null))
                {
                    continue;
                }

                if (quest.OncePerMemberPerDay && !Contribute(progress, quest.QuestId))
                {
                    continue;
                }

                // A member still earns their own share of a mission the family has already finished that day.
                if (row?.CompletedAt != null)
                {
                    continue;
                }

                var count = objective switch
                {
                    FamilyQuestObjective.FamilyLevel => progress.Family.FamilyLevel >= quest.Parameter ? quest.Target : 0,
                    _ => (row?.Progress ?? previous?.Progress ?? 0)
                        + (previous != null && progress.Completed.Contains(previous.QuestId) ? 0 : amount)
                };
                if (count <= (row?.Progress ?? 0))
                {
                    continue;
                }

                row ??= new FamilyQuestProgressDto { FamilyId = progress.Family.FamilyId, QuestId = quest.QuestId };
                row.Progress = Math.Min(count, quest.Target);
                row.ProgressedAt = progress.Now;
                progress.Quests[quest.QuestId] = row;
                progress.Changed.Add(row);
                if (count < quest.Target)
                {
                    continue;
                }

                row.CompletedAt = progress.Now;
                row.TotalCompletions++;
                progress.Completed.Add(quest.QuestId);
                experience += quest.Experience;
            }

            return experience;
        }

        // False when nobody in particular took part, or whoever did has already had their share that day.
        private static bool Contribute(Progress progress, short questId)
        {
            progress.Contributions.TryGetValue(questId, out var contribution);
            if (progress.CharacterId is not { } characterId || contribution?.ContributedAt >= FamilyDay.StartOf(progress.Now))
            {
                return false;
            }

            contribution ??= new FamilyQuestContributionDto
            {
                FamilyId = progress.Family.FamilyId, QuestId = questId, CharacterId = characterId
            };
            contribution.ContributedAt = progress.Now;
            progress.Contributions[questId] = contribution;
            progress.NewContributions.Add(contribution);
            return true;
        }

        private async Task<FamilyExperienceGain> SaveAsync(Progress progress, FamilyCharacterDto? membership)
        {
            await familyDao.TryInsertOrUpdateAsync(progress.Family).OrThrowAsync();
            if (membership != null)
            {
                await familyCharacterDao.TryInsertOrUpdateAsync(membership).OrThrowAsync();
            }

            foreach (var row in progress.Changed.Distinct())
            {
                await familyQuestProgressDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
            }

            foreach (var contribution in progress.NewContributions)
            {
                await familyQuestContributionDao.TryInsertOrUpdateAsync(contribution).OrThrowAsync();
            }

            return new FamilyExperienceGain(progress.Family.FamilyLevel, progress.Family.FamilyLevel > progress.PreviousLevel)
            {
                CompletedQuestIds = progress.Completed,
                Contributions = progress is { CharacterId: { } characterId, MemberExperience: > 0 }
                    ? [new MissionContribution(characterId, progress.MemberExperience)]
                    : []
            };
        }

        private sealed class Progress(FamilyDto family, Dictionary<short, FamilyQuestProgressDto> quests,
            Dictionary<short, FamilyQuestContributionDto> contributions, long? characterId, Instant now)
        {
            public FamilyDto Family { get; } = family;
            public byte PreviousLevel { get; } = family.FamilyLevel;
            public Dictionary<short, FamilyQuestProgressDto> Quests { get; } = quests;
            public Dictionary<short, FamilyQuestContributionDto> Contributions { get; } = contributions;
            public long? CharacterId { get; } = characterId;
            public Instant Now { get; } = now;
            public int MemberExperience { get; set; }
            public List<FamilyQuestProgressDto> Changed { get; } = [];
            public List<FamilyQuestContributionDto> NewContributions { get; } = [];
            public List<short> Completed { get; } = [];
        }
    }
}
