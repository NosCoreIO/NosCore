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
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class ShopParser(IDao<ShopDto, int> shopDao, IDao<ShopItemDto, int> shopItemDao, IDao<ShopSkillDto, int> shopSkillDao,
        IDao<MapNpcDto, int> mapNpcDao, ILogger<ShopParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertShopsAsync(input.Packets);

        public async Task InsertShopsAsync(IReadOnlyList<IPacket> packets)
        {
            var npcs = (await mapNpcDao.LoadAllAsync()).ToDictionary(s => s.MapNpcId);
            var known = new Dictionary<int, ShopDto>();
            foreach (var packet in packets.OfType<ShopPacket>().Where(s => s.VisualType == VisualType.Npc))
            {
                if (npcs.TryGetValue((int)packet.VisualId, out var npc) && packet.ShopType is { } shopType)
                {
                    known.TryAdd((int)packet.VisualId, new ShopDto
                    {
                        MapNpcId = (int)packet.VisualId,
                        MenuType = packet.MenuType,
                        ShopType = shopType,
                        NameI18NKey = ShopNames.KeyOf(npc.MapId, npc.VNum)
                    });
                }
            }

            foreach (var npc in npcs.Values.Where(s => !known.ContainsKey(s.MapNpcId)))
            {
                if (npc.Dialog is { } dialog && NpcShops.All.TryGetValue(dialog, out var shop))
                {
                    known[npc.MapNpcId] = new ShopDto
                    {
                        MapNpcId = npc.MapNpcId,
                        MenuType = NpcShops.MenuTypeOf(shop.ShopType),
                        ShopType = shop.ShopType,
                        NameI18NKey = ShopNames.KeyOf(npc.MapId, npc.VNum)
                    };
                }
            }

            // A shop stored on a captured NPC that the capture does not show was put there by an
            // earlier import that mixed up NPC ids.
            var capturedNpcs = CaptureSessions.NpcIds(packets);
            var stored = await shopDao.LoadAllAsync();
            await CapturedRows.DeleteShopsAsync(shopDao, shopItemDao, shopSkillDao, stored
                .Where(s => capturedNpcs.Contains(s.MapNpcId) && !known.ContainsKey(s.MapNpcId))
                .Select(s => s.ShopId).ToList());

            var shops = new List<ShopDto>();
            foreach (var shop in known.Values)
            {
                var row = stored.FirstOrDefault(s => s.MapNpcId == shop.MapNpcId);
                if (row == null)
                {
                    shops.Add(shop);
                }
                else if ((row.MenuType, row.ShopType, row.NameI18NKey) != (shop.MenuType, shop.ShopType, shop.NameI18NKey))
                {
                    row.MenuType = shop.MenuType;
                    row.ShopType = shop.ShopType;
                    row.NameI18NKey = shop.NameI18NKey;
                    shops.Add(row);
                }
            }

            await shopDao.TryInsertOrUpdateAsync(shops).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.SHOPS_PARSED], shops.Count);
        }
    }
}
