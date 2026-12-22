//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NosCore.Algorithm.BazaarFeeService;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Bazaar;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    // The master is the only party that sees every channel, so every bazaar change happens
    // here, under the listing's lock, in one transaction with its operation record. Each
    // operation carries an id chosen by the channel: a retried id replays its first result.
    // Register, buy and claim stay pending until the channel applied its side and settles
    // them, or could not and compensates them; a claim never pays for a pending buy.
    public class BazaarService(IBazaarRegistry bazaarRegistry, IDao<BazaarItemDto, long> bazaarItemDao,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<BazaarOperationDto, Guid> bazaarOperationDao,
            IDaoTransactionScope transactionScope, IClock clock, IBazaarFeeService bazaarFeeService, IBazaarLedgerService ledger)
        : IBazaarService
    {
        public async Task<LanguageKey> AddBazaarAsync(Guid operationId, Guid itemInstanceId, long characterId,
            string? characterName, bool hasMedal, long price, bool isPackage, short duration, short amount)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            using var sellerClaim = await ledger.SellerLock(characterId).AcquireAsync();
            var replay = await ledger.FindOperationAsync(operationId);
            if (replay != null)
            {
                return replay.Type == BazaarOperationType.Register && replay.State != BazaarOperationState.Compensated
                    ? LanguageKey.OBJECT_IN_BAZAAR
                    : throw new InvalidOperationException();
            }

            if (bazaarRegistry.CountBySellerId(characterId) > 10 * (hasMedal ? 10 : 1) - 1)
            {
                return LanguageKey.LIMIT_EXCEEDED;
            }

            var item = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == itemInstanceId);
            if ((item == null) || (item.Amount != amount) || (amount <= 0) || (price < 0))
            {
                throw new ArgumentException();
            }

            BazaarItemDto? listing;
            await using (var transaction = transactionScope.Begin())
            {
                listing = await bazaarItemDao.TryInsertOrUpdateAsync(new BazaarItemDto
                {
                    Amount = amount,
                    DateStart = clock.GetCurrentInstant(),
                    Duration = duration,
                    IsPackage = isPackage,
                    MedalUsed = hasMedal,
                    Price = price,
                    SellerId = characterId,
                    ItemInstanceId = item.Id
                });
                if ((listing == null) || !await ledger.RecordAsync(operationId, BazaarOperationType.Register,
                        listing.BazaarItemId, characterId, amount, price))
                {
                    throw new InvalidOperationException();
                }

                await transaction.CommitAsync();
            }

            bazaarRegistry.Hide(listing.BazaarItemId);
            bazaarRegistry.Register(listing.BazaarItemId, new BazaarLink
            {
                BazaarItem = listing,
                SellerName = characterName,
                ItemInstance = (ItemInstanceDto)item
            });
            return LanguageKey.OBJECT_IN_BAZAAR;
        }

        public async Task<bool> BuyBazaarAsync(Guid operationId, long id, short count, long price, long buyerId)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            using var claim = await ledger.ListingLock(id).AcquireAsync();
            var replay = await ledger.FindOperationAsync(operationId);
            if (replay != null)
            {
                return replay.Type == BazaarOperationType.Buy && replay.BazaarItemId == id
                    && replay.CharacterId == buyerId && replay.State != BazaarOperationState.Compensated;
            }

            var bzlink = bazaarRegistry.GetById(id);
            if (bzlink?.BazaarItem is not { } listing || bzlink.ItemInstance is not { } item
                || bazaarRegistry.IsHidden(id) || count <= 0 || listing.SellerId == buyerId
                || listing.Price != price || item.Amount < count || listing.ExpiresAt() <= clock.GetCurrentInstant()
                || item.ItemDeleteTime <= clock.GetCurrentInstant()
                || (listing.IsPackage && (count != listing.Amount || item.Amount != listing.Amount)))
            {
                return false;
            }

            if (!await ledger.CommitAsync(
                    () => ledger.SaveItemAmountAsync(item, (short)(item.Amount - count)),
                    () => ledger.RecordAsync(operationId, BazaarOperationType.Buy, id, buyerId, count, price)))
            {
                return false;
            }

            item.Amount -= count;
            return true;
        }

        public async Task<BazaarLink?> ModifyBazaarAsync(Guid operationId, long id, long sellerId, long price)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            using var claim = await ledger.ListingLock(id).AcquireAsync();
            var bzlink = bazaarRegistry.GetById(id);
            var replay = await ledger.FindOperationAsync(operationId);
            if (replay != null)
            {
                return replay.Type == BazaarOperationType.Modify && replay.BazaarItemId == id ? bzlink : null;
            }

            if (bzlink?.BazaarItem is not { } listing || bzlink.ItemInstance is not { } item
                || listing.SellerId != sellerId || price < 0 || bazaarRegistry.IsHidden(id)
                || listing.Amount != item.Amount || await ledger.PendingBuysAsync(id) > 0)
            {
                return null;
            }

            var updated = GameObjectMapper.ToBazaarItemDto(listing);
            updated.Price = price;
            if (!await ledger.CommitAsync(
                    async () => await bazaarItemDao.TryInsertOrUpdateAsync(updated) != null,
                    () => ledger.RecordAsync(operationId, BazaarOperationType.Modify, id, sellerId, item.Amount, price,
                        BazaarOperationState.Settled)))
            {
                return null;
            }

            listing.Price = price;
            return bzlink;
        }

        public async Task<BazaarClaim?> ClaimBazaarAsync(Guid operationId, long id, long sellerId)
        {
            using var operationClaim = await ledger.OperationLock(operationId).AcquireAsync();
            using var claim = await ledger.ListingLock(id).AcquireAsync();
            var bzlink = bazaarRegistry.GetById(id);
            var replay = await ledger.FindOperationAsync(operationId);
            if (replay != null)
            {
                return replay.Type == BazaarOperationType.Claim && replay.BazaarItemId == id
                    && replay.CharacterId == sellerId && replay.State != BazaarOperationState.Compensated
                    && bzlink?.BazaarItem != null
                        ? ToClaim(bzlink, replay)
                        : null;
            }

            if (bzlink?.BazaarItem is not { } listing || bzlink.ItemInstance is not { } item
                || listing.SellerId != sellerId || bazaarRegistry.IsHidden(id))
            {
                return null;
            }

            var pending = await ledger.PendingBuysAsync(id);
            var sold = listing.Amount - item.Amount - pending;
            if ((item.Amount < 0) || (sold < 0) || ((sold == 0) && (item.Amount == 0)))
            {
                return null;
            }

            var gross = listing.Price * sold;
            var taxes = bazaarFeeService.GetSaleTax(gross, listing.MedalUsed);
            var operation = ledger.NewOperation(operationId, BazaarOperationType.Claim, id, sellerId, item.Amount,
                listing.Price);
            operation.SoldAmount = (short)sold;
            operation.Gold = gross - taxes;
            operation.Taxes = taxes;
            if (!await ledger.CommitAsync(async () => await bazaarOperationDao.TryInsertOrUpdateAsync(operation) != null))
            {
                return null;
            }

            bazaarRegistry.Hide(id);
            return ToClaim(bzlink, operation);
        }

        private static BazaarClaim ToClaim(BazaarLink bzlink, BazaarOperationDto operation)
        {
            ItemInstanceDto? returned = null;
            if ((operation.Amount > 0)
                && (GameObjectMapper.CopyItemInstance(bzlink.ItemInstance) is ItemInstanceDto copy))
            {
                returned = copy;
                returned.Amount = operation.Amount;
            }

            return new BazaarClaim
            {
                Listing = GameObjectMapper.ToBazaarItemDto(bzlink.BazaarItem),
                Item = returned,
                SoldAmount = operation.SoldAmount,
                ReturnedAmount = operation.Amount,
                Gold = operation.Gold,
                Taxes = operation.Taxes
            };
        }
    }
}
