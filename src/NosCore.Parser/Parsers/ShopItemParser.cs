//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public sealed class IncompleteShopStockException : Exception;

    public class ShopItemParser(IDao<ShopItemDto, int> shopItemDao, IDao<ShopDto, int> shopDao, IDao<MapNpcDto, int> mapNpcDao, IDao<ItemDto, short> itemDao, ILogger<ShopItemParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertShopItemsAsync(input.Packets);

        public async Task InsertShopItemsAsync(IReadOnlyList<IPacket> packets)
        {
            var shopitems = new List<ShopItemDto>();
            var shopdb = await shopDao.LoadAllAsync();
            var npcs = (await mapNpcDao.LoadAllAsync()).ToDictionary(s => s.MapNpcId);
            var items = (await itemDao.LoadAllAsync()).ToDictionary(s => s.VNum, s => s.ItemType);
            var opened = new HashSet<int>();
            var unmatched = new HashSet<int>();
            // If a page was recorded twice, keep the copy that includes the client's request.
            foreach (var (npcId, tab, sold) in ItemPages(packets).OrderByDescending(p => p.Tab.HasValue))
            {
                var shop = shopdb.FirstOrDefault(s => s.MapNpcId == npcId);
                if (shop == null)
                {
                    continue;
                }

                var npc = npcs.GetValueOrDefault(shop.MapNpcId);
                foreach (var item in sold)
                {
                    opened.Add(shop.ShopId);
                    var vnum = item.VNum;
                    // A shop can use the negative of a Miniland item's number as an alias.
                    if (vnum is < 0 and > short.MinValue && !items.ContainsKey(vnum))
                    {
                        vnum = short.Abs(vnum);
                    }

                    if (!items.TryGetValue(vnum, out var itemType))
                    {
                        if (unmatched.Add(shop.ShopId))
                        {
                            logger.LogWarning(logLanguage[LogLanguageKey.SHOPITEMS_INCOMPLETE], shop.MapNpcId, item.VNum);
                        }

                        continue;
                    }

                    var sitem = new ShopItemDto
                    {
                        ShopId = shop.ShopId,
                        Type = tab ?? NpcShops.TabWithoutRequest(npc?.VNum, shop.ShopType, itemType),
                        Slot = (byte)item.Slot,
                        ItemVNum = vnum,
                        Rare = item.UpgradeDesign != null ? (short)(item.RareAmount ?? -1) : (short)0,
                        Upgrade = item.UpgradeDesign is { } upgrade ? (byte)upgrade : (byte)0
                    };

                    if (shopitems.Any(s => s.ItemVNum.Equals(sitem.ItemVNum) && s.ShopId.Equals(sitem.ShopId)))
                    {
                        continue;
                    }

                    shopitems.Add(sitem);
                }
            }

            foreach (var group in shopitems.GroupBy(s => s.ShopId))
            {
                var shopItemDtos = group.OrderBy(s => s.Slot).ToList();
                for (byte i = 0; i < shopItemDtos.Count; i++)
                {
                    shopItemDtos[i].Slot = i;
                }
            }

            foreach (var shop in shopdb.Where(s => !opened.Contains(s.ShopId)))
            {
                if (npcs.GetValueOrDefault(shop.MapNpcId)?.Dialog is { } dialog && NpcShops.All.TryGetValue(dialog, out var known)
                    && known.ShopType == shop.ShopType)
                {
                    shopitems.AddRange(known.ItemVNums.Where(items.ContainsKey).Select((vNum, slot) => new ShopItemDto
                    {
                        ShopId = shop.ShopId,
                        Type = known.Tab,
                        Slot = (byte)slot,
                        ItemVNum = vNum
                    }));
                }
            }

            // The capture is the whole stock of the shops of the NPCs it shows.
            var capturedNpcs = CaptureSessions.NpcIds(packets);
            var capturedShops = shopdb.Where(s => capturedNpcs.Contains(s.MapNpcId)).Select(s => s.ShopId).ToHashSet();
            var stored = await shopItemDao.LoadAllAsync();
            var desired = shopitems.Select(s => (s.ShopId, s.ItemVNum)).ToHashSet();
            await shopItemDao.TryDeleteAsync(stored
                .Where(s => capturedShops.Contains(s.ShopId) && !desired.Contains((s.ShopId, s.ItemVNum)))
                .Select(s => s.ShopItemId).ToList()).OrThrowAsync();

            var storedByKey = stored.GroupBy(s => (s.ShopId, s.ItemVNum)).ToDictionary(g => g.Key, g => g.First());
            var changed = new List<ShopItemDto>();
            foreach (var item in shopitems)
            {
                if (!storedByKey.TryGetValue((item.ShopId, item.ItemVNum), out var row))
                {
                    changed.Add(item);
                }
                else if ((row.Type, row.Slot, row.Rare, row.Upgrade) != (item.Type, item.Slot, item.Rare, item.Upgrade))
                {
                    row.Type = item.Type;
                    row.Slot = item.Slot;
                    row.Rare = item.Rare;
                    row.Upgrade = item.Upgrade;
                    changed.Add(row);
                }
            }

            await shopItemDao.TryInsertOrUpdateAsync(changed).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.SHOPITEMS_PARSED], changed.Count);
            if (unmatched.Count > 0)
            {
                // Later steps replace skills, recipes and quest progress even when the import will fail.
                throw new IncompleteShopStockException();
            }
        }

        private static IEnumerable<(long NpcId, byte? Tab, IEnumerable<NInvItemSubPacket> Items)> ItemPages(IReadOnlyList<IPacket> packets)
        {
            ShoppingPacket? request = null;
            foreach (var packet in packets)
            {
                switch (packet)
                {
                    case ShoppingPacket shopping:
                        request = shopping;
                        break;
                    case NInvPacket { VisualType: VisualType.Npc, Items: { } sold } inventory:
                        byte? tab = request is { VisualType: VisualType.Npc } && request.VisualId == inventory.VisualId
                            ? (byte)request.ShopType : null;
                        yield return (inventory.VisualId, tab, sold.OfType<NInvItemSubPacket>());
                        request = null;
                        break;
                    case NInvPacket or NpcReqPacket or AtPacket or CMapPacket { IsEntering: true }:
                        request = null;
                        break;
                }
            }
        }
    }
}
