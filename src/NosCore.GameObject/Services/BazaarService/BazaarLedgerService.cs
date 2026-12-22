//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Core.Concurrency;
using System.Collections.Concurrent;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Bazaar;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarLedgerService
    {
        AsyncLock OperationLock(Guid id);

        AsyncLock ListingLock(long id);

        AsyncLock SellerLock(long id);

        Task<BazaarOperationDto?> FindOperationAsync(Guid operationId);

        // The amount of a listing reserved by buys not settled or compensated yet.
        Task<int> PendingBuysAsync(long id);

        BazaarOperationDto NewOperation(Guid operationId, BazaarOperationType type, long id, long characterId,
            short amount, long price, BazaarOperationState state = BazaarOperationState.Pending);

        Task<bool> RecordAsync(Guid operationId, BazaarOperationType type, long id, long characterId,
            short amount, long price, BazaarOperationState state = BazaarOperationState.Pending);

        Task<bool> ForgetAppliedAsync(Guid operationId);

        Task<bool> SetStateAsync(BazaarOperationDto operation, BazaarOperationState state);

        Task<bool> SaveItemAmountAsync(ItemInstanceDto item, short amount);

        // Runs every step in one transaction; false, with nothing kept, as soon as one fails.
        Task<bool> CommitAsync(params Func<Task<bool>>[] steps);
    }

    // The record of every bazaar operation by its id, and the locks and transaction they all go through.
    public class BazaarLedgerService(IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<BazaarOperationDto, Guid> bazaarOperationDao,
            IDaoTransactionScope transactionScope, IClock clock, IDao<AppliedBazaarOperationDto, Guid> appliedOperationDao)
        : IBazaarLedgerService
    {
        private static readonly ConcurrentDictionary<long, AsyncLock> ListingLocks = new();
        private static readonly ConcurrentDictionary<long, AsyncLock> SellerLocks = new();

        // Every operation takes its id's lock before the listing's, so a request and its
        // compensation never both decide the id is new.
        private static readonly AsyncLock[] OperationLocks = Enumerable.Range(0, 64).Select(_ => new AsyncLock()).ToArray();

        public AsyncLock OperationLock(Guid id) =>
            OperationLocks[(id.GetHashCode() & int.MaxValue) % OperationLocks.Length];

        public AsyncLock ListingLock(long id) => ListingLocks.GetOrAdd(id, _ => new AsyncLock());

        public AsyncLock SellerLock(long id) => SellerLocks.GetOrAdd(id, _ => new AsyncLock());

        public async Task<BazaarOperationDto?> FindOperationAsync(Guid operationId) =>
            await bazaarOperationDao.FirstOrDefaultAsync(s => s.BazaarOperationId == operationId);

        public async Task<int> PendingBuysAsync(long id) =>
            (await bazaarOperationDao.Where(s => s.BazaarItemId == id && s.State == BazaarOperationState.Pending
                && s.Type == BazaarOperationType.Buy).ToListAsync())
            .Sum(s => s.Amount);

        public BazaarOperationDto NewOperation(Guid operationId, BazaarOperationType type, long id, long characterId,
            short amount, long price, BazaarOperationState state = BazaarOperationState.Pending) => new()
        {
            BazaarOperationId = operationId,
            Type = type,
            State = state,
            BazaarItemId = id,
            CharacterId = characterId,
            Amount = amount,
            Price = price,
            CreatedAt = clock.GetCurrentInstant()
        };

        public async Task<bool> RecordAsync(Guid operationId, BazaarOperationType type, long id, long characterId,
            short amount, long price, BazaarOperationState state = BazaarOperationState.Pending) =>
            await bazaarOperationDao.TryInsertOrUpdateAsync(
                NewOperation(operationId, type, id, characterId, amount, price, state)) != null;

        public async Task<bool> ForgetAppliedAsync(Guid operationId) =>
            await appliedOperationDao.FirstOrDefaultAsync(s => s.BazaarOperationId == operationId) == null
            || await appliedOperationDao.TryDeleteAsync(operationId) != null;

        public async Task<bool> SetStateAsync(BazaarOperationDto operation, BazaarOperationState state)
        {
            var updated = GameObjectMapper.ToBazaarOperationDto(operation);
            updated.State = state;
            return await bazaarOperationDao.TryInsertOrUpdateAsync(updated) != null;
        }

        public async Task<bool> SaveItemAmountAsync(ItemInstanceDto item, short amount)
        {
            var updated = GameObjectMapper.CopyItemInstance(item);
            updated.Amount = amount;
            return await itemInstanceDao.TryInsertOrUpdateAsync(updated) != null;
        }

        // The registry is only touched after the commit, so memory never shows a change the
        // database rolled back. Settle and compensate throw on a failed commit instead of
        // refusing, so the channel keeps retrying them.
        public async Task<bool> CommitAsync(params Func<Task<bool>>[] steps)
        {
            await using var transaction = transactionScope.Begin();
            foreach (var step in steps)
            {
                if (!await step())
                {
                    return false;
                }
            }

            await transaction.CommitAsync();
            return true;
        }
    }
}
