//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.BazaarService
{
    // The channels write the listings; the master keeps what players see of them, and drops those nobody collected.
    public class BazaarService(IBazaarRegistry bazaarRegistry, IDao<BazaarItemDto, long> bazaarItemDao,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<CharacterDto, long> characterDao, IDaoTransactionScope transactionScope, IClock clock)
        : IBazaarService
    {
        public Task<bool> RefreshAsync(long id) => bazaarRegistry.RefreshAsync(id);

        public async Task RefreshMissedAsync()
        {
            var shown = bazaarRegistry.GetAll().ToDictionary(s => s.BazaarItem.BazaarItemId);
            var sellerIds = shown.Values.Select(s => s.BazaarItem.SellerId).ToHashSet();
            var names = await characterDao.Where(s => sellerIds.Contains(s.CharacterId))
                .Select(s => new { s.CharacterId, s.Name }).ToDictionaryAsync(s => s.CharacterId, s => s.Name);
            var stored = await bazaarItemDao.Where(s => s.BazaarItemId > 0)
                .Select(s => new { s.BazaarItemId, s.Revision }).ToListAsync();
            var changed = stored.Where(s => !shown.TryGetValue(s.BazaarItemId, out var link)
                    || link.BazaarItem.Revision != s.Revision || link.SellerName != names.GetValueOrDefault(link.BazaarItem.SellerId))
                .Select(s => s.BazaarItemId);
            foreach (var id in shown.Keys.Except(stored.Select(s => s.BazaarItemId)).Concat(changed))
            {
                await RefreshAsync(id);
            }
        }

        public async Task<int> DeleteUncollectedAsync()
        {
            var now = clock.GetCurrentInstant();
            var due = bazaarRegistry.GetAll().Where(s => s.BazaarItem.DeletedAt() <= now).Select(s => s.BazaarItem).ToList();
            var deleted = 0;
            foreach (var listing in due)
            {
                if (await DeleteAsync(listing))
                {
                    deleted++;
                }

                await RefreshAsync(listing.BazaarItemId);
            }

            return deleted;
        }

        private async Task<bool> DeleteAsync(BazaarItemDto listing)
        {
            await using var transaction = transactionScope.Begin();
            if (await bazaarItemDao.TryDeleteAsync(listing.BazaarItemId) == null
                || await itemInstanceDao.TryDeleteAsync(listing.ItemInstanceId) == null)
            {
                return false;
            }

            await transaction.CommitAsync();
            return true;
        }
    }
}
