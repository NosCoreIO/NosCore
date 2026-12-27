//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShopService;

public sealed class ShopNameService(List<ShopDto> shops, List<NpcTalkDto> npcTalks, INpcMonsterCatalog npcMonsters,
    IDao<I18NQuestDto, int> ownNames, IDao<I18NNpcMonsterTalkDto, int> dialogTitles, IDao<I18NNpcMonsterDto, int> npcNames) : IShopNameService
{
    public async Task<IReadOnlyDictionary<int, I18NString>> LoadAsync(IReadOnlyCollection<MapNpcDto> npcs)
    {
        // An NPC opens the first of its shops.
        var ownKeys = shops.GroupBy(shop => shop.MapNpcId).ToDictionary(group => group.Key, group => group.First().NameI18NKey);
        var talkKeys = npcTalks.ToDictionary(talk => talk.DialogId, talk => talk.NameI18NKey);
        var shopkeepers = npcs.Where(npc => ownKeys.ContainsKey(npc.MapNpcId))
            .Select(npc => (npc.MapNpcId, Own: ownKeys[npc.MapNpcId],
                Title: npc.Dialog is { } dialog ? talkKeys.GetValueOrDefault(dialog) : null,
                Npc: npcMonsters.GetNpcMonster(npc.VNum)?.NameI18NKey))
            .ToList();

        var own = await ReadAsync(ownNames, shopkeepers.Select(shop => shop.Own), keys => text => keys.Contains(text.Key));
        var titles = await ReadAsync(dialogTitles, shopkeepers.Select(shop => shop.Title), keys => text => keys.Contains(text.Key));
        var kinds = await ReadAsync(npcNames, shopkeepers.Select(shop => shop.Npc), keys => text => keys.Contains(text.Key));

        return shopkeepers.ToDictionary(shop => shop.MapNpcId, shop => string.IsNullOrEmpty(shop.Own)
            ? titles.GetValueOrDefault(shop.Title ?? "") is { HasText: true } title ? title : kinds.GetValueOrDefault(shop.Npc ?? "") ?? new I18NString()
            : own.GetValueOrDefault(shop.Own) ?? new I18NString());
    }

    private static async Task<Dictionary<string, I18NString>> ReadAsync<TText>(IDao<TText, int> texts, IEnumerable<string?> wanted,
        Func<List<string>, Expression<Func<TText, bool>>> named) where TText : class, II18NDto
    {
        var keys = wanted.OfType<string>().Where(key => key.Length > 0).Distinct().ToList();
        return (await texts.Where(named(keys)).ToListAsync())
            .GroupBy(text => text.Key)
            .ToDictionary(group => group.Key, group => new I18NString(group));
    }
}
