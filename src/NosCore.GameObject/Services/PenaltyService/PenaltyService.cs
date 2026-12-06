//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Core.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infastructure;

namespace NosCore.GameObject.Services.PenaltyService
{
    // An account's running penalties are read in one query and kept for a few seconds, so a
    // reward handed out on every kill does not query the table each time. A penalty given or
    // lifted on another channel is seen once that snapshot expires.
    public sealed class PenaltyService(IDao<PenaltyLogDto, int> penaltyLogDao, IDao<CharacterDto, long> characterDao,
        IDao<AccountDto, long> accountDao, IClock clock) : IPenaltyService, ISingletonService
    {
        public static readonly Instant Forever = Instant.FromUtc(9999, 1, 1, 0, 0);

        public static readonly Duration SnapshotLifetime = Duration.FromSeconds(10);

        private readonly ConcurrentDictionary<long, Snapshot> _snapshots = new();

        public Task<Duration?> GetMuteLeftAsync(long accountId)
        {
            var end = LatestEnd(accountId, PenaltyType.Muted);
            return Task.FromResult(end == null ? (Duration?)null : end.Value - clock.GetCurrentInstant());
        }

        public Task<bool> IsBannedAsync(long accountId) => IsRunningAsync(accountId, PenaltyType.Banned);

        public Task<bool> IsRunningAsync(long accountId, PenaltyType penalty) =>
            Task.FromResult(LatestEnd(accountId, penalty) != null);

        public async Task<bool> IsRunningForCharacterAsync(long characterId, PenaltyType penalty)
        {
            var character = await characterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId);
            return character != null && LatestEnd(character.AccountId, penalty) != null;
        }

        public async Task<AccountDto?> FindAccountAsync(string? characterName, int serverId)
        {
            if (string.IsNullOrEmpty(characterName))
            {
                return null;
            }

            var character = await characterDao.FirstOrDefaultAsync(c =>
                c.Name == characterName && c.ServerId == serverId && c.State == CharacterState.Active);
            return character == null ? null : await accountDao.FirstOrDefaultAsync(a => a.AccountId == character.AccountId);
        }

        public bool MayPunish(AccountDto moderator, AccountDto target) =>
            target.AccountId != moderator.AccountId && target.Authority < moderator.Authority;

        public int Count(long accountId, PenaltyType penalty) =>
            penaltyLogDao.Where(s => s.AccountId == accountId && s.Penalty == penalty)?.Count() ?? 0;

        public async Task GiveAsync(long accountId, PenaltyType penalty, Instant end, string reason, string adminName)
        {
            await penaltyLogDao.TryInsertOrUpdateAsync(new PenaltyLogDto
            {
                AccountId = accountId,
                Penalty = penalty,
                DateStart = clock.GetCurrentInstant(),
                DateEnd = end,
                Reason = reason,
                AdminName = adminName,
            }).OrThrowAsync();
            _snapshots.TryRemove(accountId, out _);
        }

        public async Task<bool> LiftAsync(long accountId, PenaltyType penalty)
        {
            var now = clock.GetCurrentInstant();
            var running = penaltyLogDao
                .Where(s => s.AccountId == accountId && s.Penalty == penalty && s.DateEnd > now)?
                .ToList();
            if (running == null || running.Count == 0)
            {
                return false;
            }

            foreach (var log in running)
            {
                log.DateEnd = now;
            }

            await penaltyLogDao.TryInsertOrUpdateAsync(running).OrThrowAsync();
            _snapshots.TryRemove(accountId, out _);
            return true;
        }

        private Instant? LatestEnd(long accountId, PenaltyType penalty)
        {
            var now = clock.GetCurrentInstant();
            if (!_snapshots.TryGetValue(accountId, out var snapshot) || now >= snapshot.ReadAt + SnapshotLifetime)
            {
                snapshot = Read(accountId, now);
                _snapshots[accountId] = snapshot;
            }

            return snapshot.Ends.TryGetValue(penalty, out var end) && end > now ? end : null;
        }

        private Snapshot Read(long accountId, Instant now)
        {
            var ends = penaltyLogDao
                .Where(s => s.AccountId == accountId && s.DateEnd > now)?
                .GroupBy(s => s.Penalty)
                .ToDictionary(g => g.Key, g => g.Max(s => s.DateEnd))
                ?? new Dictionary<PenaltyType, Instant>();
            return new Snapshot(now, ends);
        }

        private sealed record Snapshot(Instant ReadAt, IReadOnlyDictionary<PenaltyType, Instant> Ends);
    }
}
