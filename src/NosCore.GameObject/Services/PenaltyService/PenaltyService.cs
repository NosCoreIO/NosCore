//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;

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
        private int _changes;

        public async Task<Duration?> GetMuteLeftAsync(long accountId)
        {
            var end = await LatestEndAsync(accountId, PenaltyType.Muted);
            return end == null ? null : end.Value - clock.GetCurrentInstant();
        }

        public Task<bool> IsBannedAsync(long accountId) => IsRunningAsync(accountId, PenaltyType.Banned);

        public async Task<bool> IsBannedElsewhereAsync(long accountId) =>
            (await ReadAsync(accountId, clock.GetCurrentInstant())).Ends.ContainsKey(PenaltyType.Banned);

        public async Task<bool> IsRunningAsync(long accountId, PenaltyType penalty) =>
            await LatestEndAsync(accountId, penalty) != null;

        public async Task<bool> IsRunningForCharacterAsync(long characterId, PenaltyType penalty)
        {
            var character = await MapExecutor.StepAwayAsync(() => characterDao.FirstOrDefaultAsync(c => c.CharacterId == characterId));
            return character != null && await LatestEndAsync(character.AccountId, penalty) != null;
        }

        public async Task<AccountDto?> FindAccountAsync(string? characterName, int serverId)
        {
            if (string.IsNullOrEmpty(characterName))
            {
                return null;
            }

            return await MapExecutor.StepAwayAsync(async () =>
            {
                var character = await characterDao.FirstOrDefaultAsync(c =>
                    c.Name == characterName && c.ServerId == serverId && c.State == CharacterState.Active);
                return character == null ? null : await accountDao.FirstOrDefaultAsync(a => a.AccountId == character.AccountId);
            });
        }

        public bool MayPunish(AccountDto moderator, AccountDto target) =>
            target.AccountId != moderator.AccountId && target.Authority < moderator.Authority;

        public async Task<int> CountAsync(long accountId, PenaltyType penalty) =>
            await MapExecutor.StepAwayAsync(() => penaltyLogDao.Where(s => s.AccountId == accountId && s.Penalty == penalty).CountAsync());

        public async Task GiveAsync(long accountId, PenaltyType penalty, Instant end, string reason, string adminName)
        {
            await MapExecutor.StepAwayAsync(() => penaltyLogDao.TryInsertOrUpdateAsync(new PenaltyLogDto
            {
                AccountId = accountId,
                Penalty = penalty,
                DateStart = clock.GetCurrentInstant(),
                DateEnd = end,
                Reason = reason,
                AdminName = adminName,
            }).OrThrowAsync());
            Forget(accountId);
        }

        public async Task<bool> LiftAsync(long accountId, PenaltyType penalty)
        {
            var now = clock.GetCurrentInstant();
            var running = await MapExecutor.StepAwayAsync(() =>
                penaltyLogDao.Where(s => s.AccountId == accountId && s.Penalty == penalty && s.DateEnd > now).ToListAsync());
            if (running.Count == 0)
            {
                return false;
            }

            foreach (var log in running)
            {
                log.DateEnd = now;
            }

            await MapExecutor.StepAwayAsync(() => penaltyLogDao.TryInsertOrUpdateAsync(running).OrThrowAsync());
            Forget(accountId);
            return true;
        }

        private async Task<Instant?> LatestEndAsync(long accountId, PenaltyType penalty)
        {
            var now = clock.GetCurrentInstant();
            if (!_snapshots.TryGetValue(accountId, out var snapshot) || now >= snapshot.ReadAt + SnapshotLifetime)
            {
                var changes = Volatile.Read(ref _changes);
                snapshot = await ReadAsync(accountId, now);
                // One read before a penalty was given or lifted must not hide it.
                if (changes == Volatile.Read(ref _changes))
                {
                    _snapshots[accountId] = snapshot;
                }
            }

            return snapshot.Ends.TryGetValue(penalty, out var end) && end > now ? end : null;
        }

        private void Forget(long accountId)
        {
            Interlocked.Increment(ref _changes);
            _snapshots.TryRemove(accountId, out _);
        }

        private async Task<Snapshot> ReadAsync(long accountId, Instant now)
        {
            var ends = (await MapExecutor.StepAwayAsync(() => penaltyLogDao.Where(s => s.AccountId == accountId && s.DateEnd > now).ToListAsync()))
                .GroupBy(s => s.Penalty)
                .ToDictionary(g => g.Key, g => g.Max(s => s.DateEnd));
            return new Snapshot(now, ends);
        }

        private sealed record Snapshot(Instant ReadAt, IReadOnlyDictionary<PenaltyType, Instant> Ends);
    }
}
