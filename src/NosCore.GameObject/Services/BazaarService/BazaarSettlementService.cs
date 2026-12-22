//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Bazaar;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarSettlementService
    {
        Task<bool> SettleBazaarAsync(Guid operationId);

        Task<bool> CompensateBazaarAsync(Guid operationId);

        Task<int> ResolveAbandonedAsync(IReadOnlySet<long> onlineCharacterIds);

        Task<int> DeleteUncollectedAsync();
    }

    // Closing pending operations: settling what the channel applied, compensating what it could not,
    // and deleting listings nobody collected in time.
    public class BazaarSettlementService(IBazaarRegistry bazaarRegistry, IDao<BazaarItemDto, long> bazaarItemDao,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<BazaarOperationDto, Guid> bazaarOperationDao, IClock clock,
            IDao<AppliedBazaarOperationDto, Guid> appliedOperationDao, IBazaarLedgerService ledger)
        : IBazaarSettlementService
    {
        // Long enough for a live channel to have settled or compensated an operation itself.
        public static readonly Duration AbandonedAfter = Duration.FromMinutes(10);

        public async Task<bool> SettleBazaarAsync(Guid operationId)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            var operation = await ledger.FindOperationAsync(operationId);
            if (operation == null)
            {
                return false;
            }

            using var claim = await ledger.ListingLock(operation.BazaarItemId).AcquireAsync();
            operation = await ledger.FindOperationAsync(operationId);
            if (operation?.State != BazaarOperationState.Pending)
            {
                return operation?.State == BazaarOperationState.Settled;
            }

            var bzlink = bazaarRegistry.GetById(operation.BazaarItemId);
            switch (operation.Type)
            {
                case BazaarOperationType.Claim when bzlink?.BazaarItem is { } listing && bzlink.ItemInstance is { } item:
                    var amount = (short)(listing.Amount - operation.SoldAmount - operation.Amount);
                    var left = (short)(item.Amount - operation.Amount);
                    if (amount <= 0)
                    {
                        if (!await ledger.CommitAsync(
                                async () => await bazaarItemDao.TryDeleteAsync(listing.BazaarItemId) != null,
                                async () => await itemInstanceDao.TryDeleteAsync(item.Id) != null,
                                () => ledger.SetStateAsync(operation, BazaarOperationState.Settled),
                                () => ledger.ForgetAppliedAsync(operationId)))
                        {
                            throw new InvalidOperationException();
                        }

                        bazaarRegistry.Unregister(listing.BazaarItemId);
                    }
                    else
                    {
                        var updated = GameObjectMapper.ToBazaarItemDto(listing);
                        updated.Amount = amount;
                        if (!await ledger.CommitAsync(
                                async () => await bazaarItemDao.TryInsertOrUpdateAsync(updated) != null,
                                () => ledger.SaveItemAmountAsync(item, left),
                                () => ledger.SetStateAsync(operation, BazaarOperationState.Settled),
                                () => ledger.ForgetAppliedAsync(operationId)))
                        {
                            throw new InvalidOperationException();
                        }

                        listing.Amount = amount;
                        item.Amount = left;
                    }

                    bazaarRegistry.Show(operation.BazaarItemId);
                    return true;
                case BazaarOperationType.Claim:
                    return false;
                default:
                    if (!await ledger.CommitAsync(() => ledger.SetStateAsync(operation, BazaarOperationState.Settled),
                            () => ledger.ForgetAppliedAsync(operationId)))
                    {
                        throw new InvalidOperationException();
                    }

                    if (operation.Type == BazaarOperationType.Register)
                    {
                        bazaarRegistry.Show(operation.BazaarItemId);
                    }

                    return true;
            }
        }

        public async Task<bool> CompensateBazaarAsync(Guid operationId)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            var operation = await ledger.FindOperationAsync(operationId);
            if (operation == null)
            {
                // The request this undoes has not arrived yet, or never will. Recording the id as
                // compensated makes a late arrival replay as refused instead of applying.
                return await ledger.CommitAsync(() => ledger.RecordAsync(operationId, BazaarOperationType.Buy, 0, 0, 0, 0,
                    BazaarOperationState.Compensated)) ? true : throw new InvalidOperationException();
            }

            using var claim = await ledger.ListingLock(operation.BazaarItemId).AcquireAsync();
            operation = await ledger.FindOperationAsync(operationId);
            if (operation?.State != BazaarOperationState.Pending)
            {
                return operation?.State == BazaarOperationState.Compensated;
            }

            var bzlink = bazaarRegistry.GetById(operation.BazaarItemId);
            switch (operation.Type)
            {
                case BazaarOperationType.Buy when bzlink?.ItemInstance is { } item:
                    var restored = (short)(item.Amount + operation.Amount);
                    if (!await ledger.CommitAsync(
                            () => ledger.SaveItemAmountAsync(item, restored),
                            () => ledger.SetStateAsync(operation, BazaarOperationState.Compensated),
                            () => ledger.ForgetAppliedAsync(operationId)))
                    {
                        throw new InvalidOperationException();
                    }

                    item.Amount = restored;
                    return true;
                case BazaarOperationType.Register when bzlink?.BazaarItem is { } listing && bzlink.ItemInstance is { } item:
                    if (!await ledger.CommitAsync(
                            async () => await bazaarItemDao.TryDeleteAsync(listing.BazaarItemId) != null,
                            async () => await itemInstanceDao.TryDeleteAsync(item.Id) != null,
                            () => ledger.SetStateAsync(operation, BazaarOperationState.Compensated),
                            () => ledger.ForgetAppliedAsync(operationId)))
                    {
                        throw new InvalidOperationException();
                    }

                    bazaarRegistry.Unregister(listing.BazaarItemId);
                    bazaarRegistry.Show(listing.BazaarItemId);
                    return true;
                case BazaarOperationType.Claim:
                    if (!await ledger.CommitAsync(() => ledger.SetStateAsync(operation, BazaarOperationState.Compensated),
                            () => ledger.ForgetAppliedAsync(operationId)))
                    {
                        throw new InvalidOperationException();
                    }

                    bazaarRegistry.Show(operation.BazaarItemId);
                    return true;
                default:
                    return false;
            }
        }

        // An operation still pending long after it started belongs to a channel that stopped before settling it.
        // A save that stored its channel side recorded it with the character, so that record decides: settle
        // what the character holds, compensate what it never got. A character still online is left to its channel.
        public async Task<int> ResolveAbandonedAsync(IReadOnlySet<long> onlineCharacterIds)
        {
            var cutoff = clock.GetCurrentInstant() - AbandonedAfter;
            var abandoned = (await bazaarOperationDao.Where(s => s.State == BazaarOperationState.Pending
                    && s.CreatedAt < cutoff).ToListAsync())
                .Where(s => !onlineCharacterIds.Contains(s.CharacterId))
                .ToList();
            var resolved = 0;
            foreach (var operation in abandoned)
            {
                var applied = await appliedOperationDao.FirstOrDefaultAsync(s =>
                    s.BazaarOperationId == operation.BazaarOperationId) != null;
                if (applied
                        ? await SettleBazaarAsync(operation.BazaarOperationId)
                        : await CompensateBazaarAsync(operation.BazaarOperationId))
                {
                    resolved++;
                }
            }

            return resolved;
        }

        public async Task<int> DeleteUncollectedAsync()
        {
            var now = clock.GetCurrentInstant();
            var due = bazaarRegistry.GetAll()
                .Where(s => s.BazaarItem != null && s.BazaarItem.DeletedAt() <= now)
                .Select(s => s.BazaarItem.BazaarItemId)
                .ToList();
            var deleted = 0;
            foreach (var id in due)
            {
                using var claim = await ledger.ListingLock(id).AcquireAsync();
                if (bazaarRegistry.GetById(id) is not { BazaarItem: { } listing, ItemInstance: { } item }
                    || bazaarRegistry.IsHidden(id) || await ledger.PendingBuysAsync(id) > 0)
                {
                    continue;
                }

                if (!await ledger.CommitAsync(
                        async () => await bazaarItemDao.TryDeleteAsync(listing.BazaarItemId) != null,
                        async () => await itemInstanceDao.TryDeleteAsync(item.Id) != null))
                {
                    continue;
                }

                bazaarRegistry.Unregister(id);
                deleted++;
            }

            return deleted;
        }
    }
}
