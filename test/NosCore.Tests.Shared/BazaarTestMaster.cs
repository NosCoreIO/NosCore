//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.ItemGenerationService;
using NodaTime;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    // A master-side bazaar on the test database, with real DAOs and transactions.
    public class BazaarTestMaster
    {
        public BazaarTestMaster(IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<BazaarItemDto, long> bazaarItemDao,
            IDao<CharacterDto, long> characterDao, IDaoTransactionScope transactionScope, IClock clock)
        {
            ItemInstanceDao = itemInstanceDao;
            BazaarItemDao = bazaarItemDao;
            Registry = new BazaarRegistry(bazaarItemDao, itemInstanceDao, characterDao);
            Query = new BazaarQueryService(Registry, clock, new ItemCatalog(new List<ItemDto>()));
            Service = new BazaarService(Registry, bazaarItemDao, itemInstanceDao, characterDao, transactionScope, clock);
            Hub = new BazaarHub(Query, Service);
            _clock = clock;
        }

        private readonly IClock _clock;

        public IDao<IItemInstanceDto?, Guid> ItemInstanceDao { get; }

        public IDao<BazaarItemDto, long> BazaarItemDao { get; }

        public BazaarRegistry Registry { get; }

        public BazaarQueryService Query { get; }

        public BazaarService Service { get; }

        public BazaarHub Hub { get; }

        public Task<long> ListAsync(long sellerId, short vnum, short amount, long price, bool isPackage = false, bool medal = false) =>
            ListAsync(new ItemInstanceDto { Id = Guid.NewGuid(), ItemVNum = vnum, Amount = amount }, sellerId, price, isPackage, medal);

        public async Task<long> ListAsync(IItemInstanceDto instance, long sellerId, long price, bool isPackage = false, bool medal = false)
        {
            await ItemInstanceDao.TryInsertOrUpdateAsync(instance).OrThrowAsync();
            var listing = new BazaarItemDto
            {
                Amount = instance.Amount,
                DateStart = _clock.GetCurrentInstant(),
                Duration = 24,
                IsPackage = isPackage,
                MedalUsed = medal,
                Price = price,
                SellerId = sellerId,
                ItemInstanceId = instance.Id
            };
            await BazaarItemDao.TryInsertOrUpdateAsync(listing).OrThrowAsync();
            await Hub.RefreshBazaarAsync(listing.BazaarItemId);
            return listing.BazaarItemId;
        }
    }
}
