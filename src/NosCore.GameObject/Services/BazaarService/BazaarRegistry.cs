//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NosCore.Core.Concurrency;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;

namespace NosCore.GameObject.Services.BazaarService
{
    public class BazaarRegistry(IDao<BazaarItemDto, long> bazaarItemDao,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<CharacterDto, long> characterDao) : IBazaarRegistry
    {
        private readonly ConcurrentDictionary<long, BazaarLink> _bazaarItems = new();

        // One refresh at a time, so an older read never replaces a newer one.
        private readonly AsyncLock _refreshing = new();

        public async Task LoadAsync()
        {
            foreach (var link in await ReadAsync(await bazaarItemDao.LoadAllAsync()))
            {
                _bazaarItems[link.BazaarItem.BazaarItemId] = link;
            }
        }

        public async Task<bool> RefreshAsync(long bazaarItemId)
        {
            using var held = await _refreshing.AcquireAsync();
            var link = (await ReadAsync(await bazaarItemDao.Where(s => s.BazaarItemId == bazaarItemId).ToListAsync())).SingleOrDefault();
            if (link == null)
            {
                _bazaarItems.TryRemove(bazaarItemId, out _);
                return false;
            }

            _bazaarItems[bazaarItemId] = link;
            return true;
        }

        // A listing collected between the two reads has lost its item and is left out.
        private async Task<List<BazaarLink>> ReadAsync(List<BazaarItemDto> listings)
        {
            var itemIds = listings.Select(o => o.ItemInstanceId).ToList();
            var sellerIds = listings.Select(o => o.SellerId).ToList();
            var items = (await itemInstanceDao.Where(s => itemIds.Contains(s.Id)).ToListAsync()).OfType<ItemInstanceDto>()
                .ToDictionary(s => s.Id);
            var sellers = await characterDao.Where(s => sellerIds.Contains(s.CharacterId)).ToListAsync();
            var names = sellers.ToDictionary(s => s.CharacterId, s => s.Name);
            return listings.Where(s => items.ContainsKey(s.ItemInstanceId)).Select(s => new BazaarLink
            {
                ItemInstance = items[s.ItemInstanceId],
                BazaarItem = s,
                SellerName = names.GetValueOrDefault(s.SellerId)
            }).ToList();
        }

        public IEnumerable<BazaarLink> GetAll() => _bazaarItems.Values;

        public BazaarLink? GetById(long bazaarItemId) =>
            _bazaarItems.TryGetValue(bazaarItemId, out var link) ? link : null;

        public IEnumerable<BazaarLink> GetBySellerId(long sellerId) =>
            _bazaarItems.Values.Where(s => s.BazaarItem.SellerId == sellerId);
    }
}
