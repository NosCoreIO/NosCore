//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarQueryService
    {
        List<BazaarLink> GetBazaar(long id, byte? index, byte? pageSize, BazaarListType? typeFilter,
            byte? subTypeFilter, byte? levelFilter, byte? rareFilter, byte? upgradeFilter, long? sellerFilter);

        List<BazaarLink> SearchBazaar(BazaarSearch search);
    }

    public class BazaarQueryService(IBazaarRegistry bazaarRegistry, IClock clock, IItemCatalog itemCatalog) : IBazaarQueryService
    {
        public List<BazaarLink> GetBazaar(long id, byte? index, byte? pageSize, BazaarListType? typeFilter,
            byte? subTypeFilter, byte? levelFilter, byte? rareFilter, byte? upgradeFilter, long? sellerFilter)
        {
            IEnumerable<BazaarLink> bzlinks;
            if (id != -1)
            {
                var item = bazaarRegistry.GetById(id);
                bzlinks = item != null ? new[] { item } : Enumerable.Empty<BazaarLink>();
            }
            else
            {
                bzlinks = sellerFilter != null
                    ? bazaarRegistry.GetBySellerId(sellerFilter.Value)
                    : bazaarRegistry.GetAll().Where(s => !bazaarRegistry.IsHidden(s.BazaarItem?.BazaarItemId ?? 0));
            }

            if (typeFilter is { } type && type != BazaarListType.Default)
            {
                var links = bzlinks.Where(s => s.ItemInstance != null).ToList();
                var vnums = links.Select(s => s.ItemInstance.ItemVNum)
                    .Concat(links.Select(s => (s.ItemInstance as BoxInstanceDto)?.HoldingVNum ?? 0))
                    .ToHashSet();
                var itemsByVNum = vnums.Select(itemCatalog.GetItem).OfType<ItemDto>().ToDictionary(s => s.VNum);
                var filter = new BazaarFilter(type, subTypeFilter ?? 0, levelFilter ?? 0, rareFilter ?? 0, upgradeFilter ?? 0);
                bzlinks = links.Where(s => itemsByVNum.TryGetValue(s.ItemInstance.ItemVNum, out var item)
                    && filter.Matches(s.ItemInstance, item, itemsByVNum));
            }

            if (pageSize is { } size)
            {
                bzlinks = bzlinks.Skip((index ?? 0) * size).Take(size);
            }

            return bzlinks.ToList();
        }

        public List<BazaarLink> SearchBazaar(BazaarSearch search)
        {
            var vnumFilter = search.ItemVNumFilter.Where(s => s != 0).ToHashSet();
            var now = clock.GetCurrentInstant();
            var searched = GetBazaar(-1, null, null, search.TypeFilter, search.SubTypeFilter, search.LevelFilter,
                    search.RareFilter, search.UpgradeFilter, null)
                .Where(s => (vnumFilter.Count == 0 || vnumFilter.Contains(s.ItemInstance.ItemVNum))
                    && s.BazaarItem.ExpiresAt() > now
                    && s.ItemInstance.Amount > 0)
                .ToList();

            var vnums = searched.Select(s => s.ItemInstance.ItemVNum).ToHashSet();
            var names = vnums.Select(itemCatalog.GetItem).OfType<ItemDto>()
                .ToDictionary(s => s.VNum, s => s.Name[search.Language]);
            var byName = searched.OrderBy(s => names.GetValueOrDefault(s.ItemInstance.ItemVNum) ?? "");
            var ordered = search.OrderFilter switch
            {
                0 => byName.ThenBy(s => s.BazaarItem.Price),
                1 => byName.ThenByDescending(s => s.BazaarItem.Price),
                2 => byName.ThenBy(s => s.BazaarItem.Amount),
                3 => byName.ThenByDescending(s => s.BazaarItem.Amount),
                _ => byName
            };

            return ordered.Skip(search.Index * search.PageSize).Take(search.PageSize).ToList();
        }
    }
}
