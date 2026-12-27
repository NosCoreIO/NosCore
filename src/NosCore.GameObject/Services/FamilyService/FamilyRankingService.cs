//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyRankingService(IDao<FamilyDto, long> familyDao,
        IDao<FamilyCharacterDto, long> familyCharacterDao,
        IDao<CharacterDto, long> characterDao, IClock clock) : IFamilyRankingService
    {
        private const int Shown = 100;

        public Task<IReadOnlyList<FamilyRankingEntry>> GetRankingAsync(FamilyRankingType type) =>
            MapExecutor.StepAwayAsync(() => ReadRankingAsync(type));

        private async Task<IReadOnlyList<FamilyRankingEntry>> ReadRankingAsync(FamilyRankingType type)
        {
            var families = await familyDao.LoadAllAsync();
            var now = clock.GetCurrentInstant();
            foreach (var family in families)
            {
                family.StartRankingMonthIfDue(now);
            }

            return type switch
            {
                FamilyRankingType.DailyExperience =>
                    Rank(families, s => (s.FamilyLevel, s.FamilyExperience), s => s.FamilyExperience),
                FamilyRankingType.DailyReputation => await RankByReputationAsync(families),
                // The client lists the running month under "Cur. FXP Rankings" and the total under the More tab.
                FamilyRankingType.CurrentExperience => RankEarned(families, s => s.RankedExperience()),
                FamilyRankingType.LastMonthExperience => RankEarned(families, s => s.RankedLastMonthExperience(now)),
                FamilyRankingType.CurrentAngels => RankEarned(Of(families, FactionType.Angel), s => s.RankedPvpPoints()),
                FamilyRankingType.CurrentDemons => RankEarned(Of(families, FactionType.Demon), s => s.RankedPvpPoints()),
                FamilyRankingType.LastMonthAngels => RankEarned(Of(families, FactionType.Angel), s => s.RankedLastMonthPvpPoints(now)),
                FamilyRankingType.LastMonthDemons => RankEarned(Of(families, FactionType.Demon), s => s.RankedLastMonthPvpPoints(now)),
                _ => new List<FamilyRankingEntry>()
            };
        }

        private static IEnumerable<FamilyDto> Of(IEnumerable<FamilyDto> families, FactionType faction) =>
            families.Where(s => s.FamilyFaction == faction);

        private static IReadOnlyList<FamilyRankingEntry> RankEarned(IEnumerable<FamilyDto> families, Func<FamilyDto, long> earned) =>
            Rank(families.Where(s => earned(s) > 0), s => (earned(s), 0), earned);

        private async Task<IReadOnlyList<FamilyRankingEntry>> RankByReputationAsync(IReadOnlyCollection<FamilyDto> families)
        {
            var familyIds = families.Select(s => s.FamilyId).ToHashSet();
            var memberships = await familyCharacterDao.Where(s => familyIds.Contains(s.FamilyId))
                .Select(s => new { s.FamilyId, s.CharacterId }).ToListAsync();
            var characterIds = memberships.Select(s => s.CharacterId).ToHashSet();
            var reputations = await characterDao.Where(s => characterIds.Contains(s.CharacterId))
                .Select(s => new { s.CharacterId, s.Reput }).ToDictionaryAsync(s => s.CharacterId, s => s.Reput);
            var byFamily = memberships
                .GroupBy(s => s.FamilyId)
                .ToDictionary(g => g.Key, g => g.Sum(m => reputations.GetValueOrDefault(m.CharacterId)));
            return Rank(families, s => (byFamily.GetValueOrDefault(s.FamilyId), 0), s => byFamily.GetValueOrDefault(s.FamilyId));
        }

        private static IReadOnlyList<FamilyRankingEntry> Rank(IEnumerable<FamilyDto> families,
            Func<FamilyDto, (long Primary, long Secondary)> order, Func<FamilyDto, long> shown)
        {
            var ordered = families.Select(s => (Family: s, Key: order(s)))
                .OrderByDescending(s => s.Key.Primary)
                .ThenByDescending(s => s.Key.Secondary)
                .ThenBy(s => s.Family.Name, StringComparer.Ordinal)
                .Take(Shown)
                .ToList();
            var entries = new List<FamilyRankingEntry>(ordered.Count);
            for (var i = 0; i < ordered.Count; i++)
            {
                var rank = i > 0 && ordered[i].Key == ordered[i - 1].Key ? entries[i - 1].Rank : i + 1;
                entries.Add(new FamilyRankingEntry(rank, ordered[i].Family.Name, ordered[i].Family.FamilyLevel, shown(ordered[i].Family)));
            }

            return entries;
        }
    }
}
