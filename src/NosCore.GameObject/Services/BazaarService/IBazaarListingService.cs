//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.BazaarService;

// The stored rows of a listing. Every change raises the listing's revision, so of two changes made at once, from
// whichever channels, the database refuses the one that commits last. Adding, selling and collecting write in the
// caller's transaction, which also stores the character.
public interface IBazaarListingService
{
    Task<bool> IsAtLimitAsync(long sellerId, bool hasMedal);

    Task<bool> AddAsync(BazaarItemDto listing, IItemInstance item, Guid copiedFrom);

    // The bought amount under an id of its own, or null when the offer is no longer the one the buyer saw.
    Task<IItemInstance?> SellAsync(long id, long buyerId, short amount, long price);

    // Closes the listing and answers what the seller gets for it, or null when there is nothing to collect.
    Task<BazaarCollection?> CollectAsync(long id, long sellerId);

    // False once anything was sold.
    Task<bool> ChangePriceAsync(long id, long sellerId, long price);
}

public record BazaarCollection(BazaarItemDto Listing, IItemInstance? Unsold, short SoldAmount, long Gold, long Taxes);
