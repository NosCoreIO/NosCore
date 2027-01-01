//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    // An NPC's production window opens through its runner, or from its dialog when the capture lacks the
    // runner, and a scroll's when the scroll is used. The window lists what it makes; showing one recipe
    // answers with the amount made and the materials.
    public class RecipeParser(IDao<RecipeDto, short> recipeDao, IDao<RecipeItemDto, short> recipeItemDao,
        IDao<MapNpcDto, int> mapNpcDao, IDao<ItemDto, short> itemDao, ILogger<RecipeParser> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertRecipesAsync(input.Packets);

        public async Task InsertRecipesAsync(IReadOnlyList<IPacket> packets)
        {
            var npcVNums = (await mapNpcDao.LoadAllAsync()).ToDictionary(s => s.MapNpcId, s => s.VNum);
            var items = (await itemDao.LoadAllAsync()).ToDictionary(s => s.VNum);
            var scrolls = items.Values
                .Where(s => s.ItemType == ItemType.Production && s.Effect == ItemEffectType.OpenProduction)
                .Select(s => s.VNum).ToHashSet();

            var listed = new Dictionary<(int? MapNpcId, short? ScrollVNum, short ItemVNum), bool>();
            var recipes = new Dictionary<(int? MapNpcId, short? ScrollVNum, short ItemVNum), (short Amount, bool IsExchange, List<RecipeItemDto> Items)>();
            var npcShowings = new Dictionary<(bool IsExchange, short ItemVNum), Dictionary<string, (int Count, short Amount, List<RecipeItemDto> Items)>>();
            var mainPocket = new Dictionary<short, short>();
            int? mapNpcId = null;
            short? scrollVNum = null;
            short? shownItem = null;
            var shownExchange = false;

            void List(IEnumerable<short> itemVNums, bool isExchange)
            {
                foreach (var itemVNum in itemVNums.Where(s => s > 0))
                {
                    listed[(mapNpcId, scrollVNum, itemVNum)] = isExchange;
                }
            }

            void Show(short amount, IEnumerable<MlistMaterialSubPacket> materials, bool isExchange)
            {
                var key = (mapNpcId, scrollVNum, shownItem ?? 0);
                if (shownItem is not { } itemVNum || shownExchange != isExchange || !listed.TryGetValue(key, out var listedExchange)
                    || listedExchange != isExchange || amount is < 0 or > short.MaxValue)
                {
                    shownItem = null;
                    return;
                }

                var items = materials.Select(s => new RecipeItemDto { ItemVNum = s.VNum, Amount = s.Amount }).ToList();
                if (mapNpcId == null)
                {
                    recipes.TryAdd(key, ((short)amount, isExchange, items));
                }
                else
                {
                    var showings = npcShowings.TryGetValue((isExchange, itemVNum), out var found) ? found : npcShowings[(isExchange, itemVNum)] = [];
                    var signature = $"{amount}:{string.Join(',', Materials(items))}";
                    showings[signature] = showings.TryGetValue(signature, out var seen) ? seen with { Count = seen.Count + 1 } : (1, (short)amount, items);
                }

                shownItem = null;
            }

            foreach (var packet in packets)
            {
                switch (packet)
                {
                    case InvPacket { Type: PocketType.Main } inv:
                        mainPocket.Clear();
                        foreach (var slot in inv.IvnSubPackets ?? [])
                        {
                            mainPocket[slot.Slot] = slot.VNum;
                        }
                        break;

                    case IvnPacket { Type: PocketType.Main, IvnSubPackets: [var change, ..] }:
                        mainPocket[change.Slot] = change.VNum;
                        break;

                    case NpcReqPacket { Type: VisualType.Npc } request:
                        mapNpcId = (int)request.TargetId;
                        scrollVNum = null;
                        break;

                    case AtPacket:
                    case MlistPacket { Type: MlistType.Recipes } menu when menu.EndOfList == PdtsePacket.CookingMarker:
                        mapNpcId = null;
                        scrollVNum = null;
                        shownItem = null;
                        break;

                    case NrunPacket { VisualId: { } npcId } nrun:
                        mapNpcId = nrun.Runner == NrunRunnerType.OpenProduction ? (int)npcId : null;
                        scrollVNum = null;
                        break;

                    case UseItemPacket use:
                        mapNpcId = null;
                        scrollVNum = use.Type == PocketType.Main && mainPocket.TryGetValue(use.Slot, out var used) && scrolls.Contains(used)
                            ? used : null;
                        break;

                    case MlistPacket { Type: MlistType.Recipes } list when mapNpcId != null || scrollVNum != null:
                        List(list.ItemVNums, false);
                        break;

                    case MlistExchangePacket { Type: MlistType.Exchanges } list when mapNpcId != null:
                        List(list.ItemVNums, true);
                        break;

                    case PdtsePacket pdtse:
                        shownItem = pdtse.Type is PdtsePacketType.ShowRecipe or PdtsePacketType.ShowExchange ? pdtse.VNum : null;
                        shownExchange = pdtse.Type == PdtsePacketType.ShowExchange;
                        break;

                    case MlistMaterialsPacket { Type: MlistType.Materials } recipe:
                        Show(recipe.Amount, recipe.Materials, false);
                        break;

                    case MlistExchangeCostPacket { Type: MlistType.ExchangeCost } exchange:
                        Show(exchange.Amount, exchange.Materials, true);
                        break;
                }
            }

            // A recipe makes the same item from the same materials at every NPC that lists it, so an NPC
            // whose window was never opened on it takes what the others show, and an answer that
            // arrived for an earlier question is outvoted.
            foreach (var ((npc, scroll, itemVNum), isExchange) in listed.Where(s => s.Key.MapNpcId != null))
            {
                if (npcShowings.TryGetValue((isExchange, itemVNum), out var showings)
                    && showings.Values.MaxBy(s => s.Count) is var (shownCount, shownAmount, shownItems)
                    && shownCount * 2 > showings.Values.Sum(s => s.Count))
                {
                    recipes[(npc, scroll, itemVNum)] = (shownAmount, isExchange, shownItems.Select(s => new RecipeItemDto { ItemVNum = s.ItemVNum, Amount = s.Amount }).ToList());
                }
            }

            // Every NPC makes what its kind of NPC makes, in the kind of window the capture shows for it or, when it
            // never opened that one, for another of its kind.
            var npcRecipes = NpcRecipes.All.ToLookup(s => s.NpcVNum);
            var windows = listed.Where(s => s.Key.MapNpcId != null).ToLookup(s => s.Key.MapNpcId ?? 0, s => s.Value);
            var windowsOfKind = listed.Where(s => s.Key.MapNpcId != null)
                .ToLookup(s => npcVNums.GetValueOrDefault(s.Key.MapNpcId ?? 0), s => s.Value);
            foreach (var (npc, vNum) in npcVNums)
            {
                var shown = windows.Contains(npc) ? windows[npc] : windowsOfKind[vNum];
                var isExchange = shown.Any() && shown.All(s => s);
                foreach (var (_, itemVNum, amount, materials) in npcRecipes[vNum])
                {
                    recipes.TryAdd((npc, null, itemVNum), (amount, isExchange,
                        materials.Select(s => new RecipeItemDto { ItemVNum = s.VNum, Amount = s.Amount }).ToList()));
                }
            }

            var scrollsByList = items.Values.Where(s => scrolls.Contains(s.VNum)).ToLookup(s => s.EffectValue, s => s.VNum);
            foreach (var (list, itemVNum, amount, materials) in ProductionListRecipes.All)
            {
                foreach (var scroll in scrollsByList[list])
                {
                    recipes.TryAdd((null, scroll, itemVNum), (amount, false,
                        materials.Select(s => new RecipeItemDto { ItemVNum = s.VNum, Amount = s.Amount }).ToList()));
                }
            }

            var desired = recipes.Select(s => (Recipe: new RecipeDto
                {
                    MapNpcId = s.Key.MapNpcId,
                    ScrollVNum = s.Key.ScrollVNum,
                    ItemVNum = s.Key.ItemVNum,
                    Amount = s.Value.Amount,
                    IsExchange = s.Value.IsExchange
                }, s.Value.Items))
                .Concat(StationRecipes())
                .Where(s => (s.Recipe.MapNpcId == null || npcVNums.ContainsKey(s.Recipe.MapNpcId.Value)) && items.ContainsKey(s.Recipe.ItemVNum)
                    && s.Items.Count > 0 && s.Items.All(m => items.ContainsKey(m.ItemVNum)))
                .ToDictionary(s => Key(s.Recipe));

            var capturedNpcs = CaptureSessions.NpcIds(packets);
            var stored = await recipeDao.LoadAllAsync();
            await CapturedRows.DeleteRecipesAsync(recipeDao, recipeItemDao, stored
                .Where(s => (s.StationVNum != null || s.MapNpcId != null && capturedNpcs.Contains(s.MapNpcId.Value))
                    && !desired.ContainsKey(Key(s)))
                .Select(s => s.RecipeId).ToList());
            var storedByKey = stored.GroupBy(Key).ToDictionary(g => g.Key, g => g.First());
            var storedItems = (await recipeItemDao.LoadAllAsync()).ToLookup(s => s.RecipeId);

            var written = new List<(RecipeDto Recipe, List<RecipeItemDto> Materials)>();
            var replacedMaterials = new List<short>();
            foreach (var (key, (recipe, materials)) in desired)
            {
                if (storedByKey.TryGetValue(key, out var row))
                {
                    var current = storedItems[row.RecipeId].ToList();
                    if (row.Amount == recipe.Amount && row.IsExchange == recipe.IsExchange && row.StationSlot == recipe.StationSlot
                        && Materials(current).SequenceEqual(Materials(materials)))
                    {
                        continue;
                    }

                    replacedMaterials.AddRange(current.Select(s => s.RecipeItemId));
                    recipe.RecipeId = row.RecipeId;
                }

                written.Add((recipe, materials));
            }

            await recipeItemDao.TryDeleteAsync(replacedMaterials).OrThrowAsync();
            await recipeDao.TryInsertOrUpdateAsync(written.Select(s => s.Recipe)).OrThrowAsync();
            var recipeItems = written.SelectMany(s => s.Materials.Select(m =>
            {
                m.RecipeId = s.Recipe.RecipeId;
                return m;
            })).ToList();
            await recipeItemDao.TryInsertOrUpdateAsync(recipeItems).OrThrowAsync();
            var count = written.Count;
            logger.LogInformation(logLanguage[LogLanguageKey.RECIPES_PARSED], count);
        }

        private static (int?, short?, short?, short) Key(RecipeDto recipe) =>
            (recipe.MapNpcId, recipe.ScrollVNum, recipe.StationVNum, recipe.ItemVNum);

        private static IEnumerable<(RecipeDto Recipe, List<RecipeItemDto> Items)> StationRecipes()
        {
            foreach (var (vnum, station) in CookingStation.ByVNum)
            {
                for (byte slot = 0; slot < station.Dishes.Length; slot++)
                {
                    var (item, amount, materials) = station.Dishes[slot];
                    yield return (new RecipeDto { StationVNum = vnum, StationSlot = slot, ItemVNum = item, Amount = amount },
                        materials.Select(s => new RecipeItemDto { ItemVNum = s.VNum, Amount = s.Amount }).ToList());
                }
            }
        }

        private static IEnumerable<(short ItemVNum, short Amount)> Materials(IEnumerable<RecipeItemDto> items) =>
            items.Select(s => (s.ItemVNum, s.Amount)).Order();
    }
}
