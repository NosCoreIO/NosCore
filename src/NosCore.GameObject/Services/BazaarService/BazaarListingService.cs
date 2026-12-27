//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ShellOptionService;

namespace NosCore.GameObject.Services.BazaarService;

public class BazaarListingService(IDao<BazaarItemDto, long> bazaarItemDao, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDaoTransactionScope transactionScope, IShellOptionService shellOptionService, IItemGenerationService itemProvider,
        IBazaarFeeService bazaarFeeService, IClock clock)
    : IBazaarListingService
{
    private const int MaxListings = 10;
    private const int MaxListingsWithMedal = 100;

    public async Task<bool> IsAtLimitAsync(long sellerId, bool hasMedal) =>
        await MapExecutor.StepAwayAsync(() => bazaarItemDao.Where(s => s.SellerId == sellerId).CountAsync()) >= (hasMedal ? MaxListingsWithMedal : MaxListings);

    public async Task<bool> AddAsync(BazaarItemDto listing, IItemInstance item, Guid copiedFrom) =>
        await StoreCopyAsync(item, copiedFrom) && await bazaarItemDao.TryInsertOrUpdateAsync(listing) != null;

    public async Task<IItemInstance?> SellAsync(long id, long buyerId, short amount, long price)
    {
        var now = clock.GetCurrentInstant();
        if (await FindAsync(id) is not var (listing, item) || amount <= 0 || listing.SellerId == buyerId
            || listing.Price != price || item.Amount < amount || listing.ExpiresAt() <= now || item.ItemDeleteTime <= now
            || (listing.IsPackage && (amount != listing.Amount || item.Amount != listing.Amount)))
        {
            return null;
        }

        var bought = itemProvider.Convert(item);
        bought.Id = Guid.NewGuid();
        bought.Amount = amount;
        item.Amount -= amount;
        return await StoreCopyAsync(bought, item.Id)
            && await itemInstanceDao.TryInsertOrUpdateAsync(item) != null
            && await StoreAsync(listing)
                ? bought
                : null;
    }

    public async Task<BazaarCollection?> CollectAsync(long id, long sellerId)
    {
        if (await FindAsync(id) is not var (listing, item) || listing.SellerId != sellerId)
        {
            return null;
        }

        var sold = (short)(listing.Amount - item.Amount);
        var gross = listing.Price * sold;
        var taxes = bazaarFeeService.GetSaleTax(gross, listing.MedalUsed);
        IItemInstance? unsold = null;
        if (item.Amount > 0)
        {
            unsold = itemProvider.Convert(item);
            await shellOptionService.AttachAsync([unsold]);
        }

        return await bazaarItemDao.TryDeleteAsync(id) != null
            && (unsold != null || await itemInstanceDao.TryDeleteAsync(item.Id) != null)
                ? new BazaarCollection(listing, unsold, sold, gross - taxes, taxes)
                : null;
    }

    public Task<bool> ChangePriceAsync(long id, long sellerId, long price) =>
        MapExecutor.StepAwayAsync(() => StorePriceAsync(id, sellerId, price));

    private async Task<bool> StorePriceAsync(long id, long sellerId, long price)
    {
        await using var transaction = transactionScope.Begin();
        if (price < 0 || await FindAsync(id) is not var (listing, item) || listing.SellerId != sellerId || listing.Amount != item.Amount)
        {
            return false;
        }

        listing.Price = price;
        if (!await StoreAsync(listing))
        {
            return false;
        }

        await transaction.CommitAsync();
        return true;
    }

    private async Task<(BazaarItemDto Listing, IItemInstanceDto Item)?> FindAsync(long id)
    {
        var listing = await bazaarItemDao.FirstOrDefaultAsync(s => s.BazaarItemId == id);
        var item = listing == null ? null : await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == listing.ItemInstanceId);
        return listing == null || item == null ? null : (listing, item);
    }

    private async Task<bool> StoreAsync(BazaarItemDto listing)
    {
        listing.Revision++;
        return await bazaarItemDao.TryInsertOrUpdateAsync(listing) != null;
    }

    // Options are stored against one instance id, so a copy under a new id needs rows of its own.
    private async Task<bool> StoreCopyAsync(IItemInstance copy, Guid from)
    {
        if (await itemInstanceDao.TryInsertOrUpdateAsync(copy) == null)
        {
            return false;
        }

        return copy is not IItemWithOptions wearable || await shellOptionService.CopyAsync(from, wearable);
    }
}
