//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class NpcExchangeParser(IDao<ItemDto, short> itemDao, IDao<NpcExchangeDto, short> npcExchangeDao,
        IDao<NpcExchangeMaterialDto, short> npcExchangeMaterialDao, ILogger<NpcExchangeParser> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertNpcExchangesAsync();

        public async Task InsertNpcExchangesAsync()
        {
            var items = (await itemDao.LoadAllAsync()).Select(s => s.VNum).ToHashSet();
            var exchanges = new List<NpcExchangeDto>();
            var materials = new List<NpcExchangeMaterialDto>();
            short exchangeId = 0;
            short materialId = 0;
            foreach (var exchange in NpcExchanges.All)
            {
                exchangeId++;
                if (!items.Contains(exchange.ItemVNum) || exchange.Materials.Any(m => !items.Contains(m.ItemVNum))
                    || (exchange.Bonus is { } bonus && !items.Contains(bonus.ItemVNum)))
                {
                    materialId += (short)exchange.Materials.Length;
                    continue;
                }

                exchanges.Add(new NpcExchangeDto
                {
                    NpcExchangeId = exchangeId,
                    Runner = exchange.Runner,
                    ItemVNum = exchange.ItemVNum,
                    Amount = exchange.Amount,
                    Dialog = exchange.Dialog,
                    Gold = exchange.Gold,
                    CardId = exchange.CardId,
                    BonusItemVNum = exchange.Bonus?.ItemVNum,
                    BonusAmount = exchange.Bonus?.Amount ?? 0,
                });
                materials.AddRange(exchange.Materials.Select(m => new NpcExchangeMaterialDto
                {
                    NpcExchangeMaterialId = ++materialId,
                    NpcExchangeId = exchangeId,
                    ItemVNum = m.ItemVNum,
                    Amount = m.Amount,
                }));
            }

            var materialIds = materials.Select(s => s.NpcExchangeMaterialId).ToHashSet();
            await npcExchangeMaterialDao.TryDeleteAsync((await npcExchangeMaterialDao.LoadAllAsync())
                .Where(s => !materialIds.Contains(s.NpcExchangeMaterialId)).Select(s => s.NpcExchangeMaterialId).ToList()).OrThrowAsync();
            var exchangeIds = exchanges.Select(s => s.NpcExchangeId).ToHashSet();
            await npcExchangeDao.TryDeleteAsync((await npcExchangeDao.LoadAllAsync())
                .Where(s => !exchangeIds.Contains(s.NpcExchangeId)).Select(s => s.NpcExchangeId).ToList()).OrThrowAsync();
            await npcExchangeDao.TryInsertOrUpdateAsync(exchanges).OrThrowAsync();
            await npcExchangeMaterialDao.TryInsertOrUpdateAsync(materials).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.NPC_EXCHANGES_PARSED], exchanges.Count);
        }
    }
}
