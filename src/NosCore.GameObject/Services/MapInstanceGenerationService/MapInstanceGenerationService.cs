//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public class MapInstanceGeneratorService(List<MapDto> maps, INpcMonsterCatalog npcMonsters,
            List<NpcTalkDto> npcTalks, List<ShopDto> shopDtos, List<ShopSkillDto> shopSkillDtos, ISkillCatalog skills, List<RecipeDto> recipeDtos, List<RecipeItemDto> recipeItemDtos,
            IDao<MapNpcDto, int> mapNpcs,
            IDao<MapMonsterDto, int> mapMonsters, IDao<PortalDto, int> portalDao, IDao<ShopItemDto, int>? shopItems,
            ILoggerFactory loggerFactory, IMapInstanceRegistry mapInstanceRegistry,
            IMapInstanceAccessorService mapInstanceAccessorService,
            IClock clock, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IMapChangeService mapChangeService,
            ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry, IItemGenerationService itemProvider,
            List<MapTypeMapDto> mapTypeMaps,
            TimeProvider time,
            MapTickFactory ticks)
        : IMapInstanceGeneratorService
    {
        private static readonly TimeSpan ArrivalWait = TimeSpan.FromSeconds(5);

        // Two players leaving each other's Miniland at once would otherwise wait on each other for good.
        private static readonly TimeSpan VisitorWait = TimeSpan.FromSeconds(5);

        public async Task AddMapInstanceAsync(MapInstance mapInstance, bool withMapPortals = true)
        {
            mapInstanceRegistry.Register(mapInstance.MapInstanceId, mapInstance);
            if (!withMapPortals)
            {
                return;
            }

            await LoadPortalsAsync(mapInstance, await portalDao.Where(s => s.SourceMapId == mapInstance.Map.MapId).ToListAsync());
        }

        public Task RemoveMapAsync(Guid mapInstanceId) => RemoveMapAsync(mapInstanceId, _ => Task.CompletedTask);

        public Task RemoveMapAsync(Guid mapInstanceId, ClientSession owner) =>
            RemoveMapAsync(mapInstanceId, map => LetVisitorsLeaveAsync(map, owner));

        // A visitor on the way out is not moved by the kick, and their entity goes with the map, so their own steps,
        // the save among them, have to finish first. Looked up after the kick: before it, one could still start leaving.
        private async Task LetVisitorsLeaveAsync(MapInstance map, ClientSession owner)
        {
            var leaving = sessionRegistry.GetClientSessionsByMapInstance(map.MapInstanceId)
                .Where(visitor => visitor != owner && visitor.TryGetCharacter(out var character) && character.IsDisconnecting)
                .Select(visitor => visitor.Disconnected)
                .ToList();
            try
            {
                await Task.WhenAll(leaving).WaitAsync(VisitorWait, time);
            }
            catch (TimeoutException)
            {
            }
        }

        private async Task RemoveMapAsync(Guid mapInstanceId, Func<MapInstance, Task> beforeItGoes)
        {
            if (mapInstanceRegistry.Unregister(mapInstanceId, out var mapInstance) && mapInstance != null)
            {
                await mapInstance.Door.CloseAsync(ArrivalWait, time);
                await mapInstance.KickAsync();
                await beforeItGoes(mapInstance);
                await mapInstance.DisposeAsync();
            }
        }

        private readonly ILogger<MapInstanceGeneratorService> _logger = loggerFactory.CreateLogger<MapInstanceGeneratorService>();

        public async Task InitializeAsync()
        {
            _logger.LogInformation(logLanguage[LogLanguageKey.LOADING_MAPINSTANCES]);
            var monsters = (await mapMonsters.LoadAllAsync()).GroupBy(u => u.MapId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var npcs = (await mapNpcs.LoadAllAsync()).GroupBy(u => u.MapId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var recipeItems = recipeItemDtos.GroupBy(s => s.RecipeId).ToDictionary(s => s.Key, s => s.ToList());
            var recipes = recipeDtos.Where(s => s.MapNpcId != null).GroupBy(s => s.MapNpcId.GetValueOrDefault()).ToDictionary(s => s.Key, s => (IReadOnlyList<Recipe>)s.Select(r =>
            {
                var recipe = GameObjectMapper.ToRecipe(r);
                recipe.Items = recipeItems.TryGetValue(r.RecipeId, out var items) ? items : new List<RecipeItemDto>();
                return recipe;
            }).ToList());

            var shopSkills = new List<ShopSkill>();
            foreach (var row in shopSkillDtos)
            {
                if (skills.GetSkill(row.SkillVNum) is not { } skill)
                {
                    continue;
                }

                var shopSkill = new ShopSkill { Skill = skill };
                GameObjectMapper.CopyTo(row, shopSkill);
                shopSkills.Add(shopSkill);
            }

            var shopItemsByShop = (shopItems == null ? [] : await shopItems.LoadAllAsync()).ToLookup(si => si.ShopId);
            var portals = (await portalDao.LoadAllAsync()).GroupBy(s => s.SourceMapId).ToDictionary(x => x.Key, x => x.ToList());

            var mapsdic = maps.ToDictionary(x => x.MapId, x => Guid.NewGuid());
            var act4Maps = mapTypeMaps.Where(m => m.MapTypeId is MapTypeType.Act4 or MapTypeType.Act42)
                .Select(m => m.MapId).ToHashSet();
            var act6OrLaterMaps = mapTypeMaps.Where(m => m.MapTypeId is MapTypeType.Act61 or MapTypeType.Act61A
                    or MapTypeType.Act61D or MapTypeType.Act62 or MapTypeType.Act7 or MapTypeType.CelestialSpire
                    or MapTypeType.Act8 or MapTypeType.Act9 or MapTypeType.Act10)
                .Select(m => m.MapId).ToHashSet();
            var expansionActs = mapTypeMaps
                .Where(m => m.MapTypeId is MapTypeType.Act8 or MapTypeType.LandOfLife or MapTypeType.Act9 or MapTypeType.Act10)
                .GroupBy(m => m.MapId)
                .ToDictionary(g => g.Key, g => g.First().MapTypeId switch
                {
                    MapTypeType.Act8 or MapTypeType.LandOfLife => (byte)8,
                    MapTypeType.Act9 => (byte)9,
                    _ => (byte)10,
                });
            var mapInstances = maps.Select(GameObjectMapper.ToMap).ToDictionary(
                map => mapsdic[map.MapId],
                map =>
                {
                    var mapinstance = CreateMapInstance(map, mapsdic[map.MapId], map.ShopAllowed,
                        map.Arena != ArenaType.None ? MapInstanceType.ArenaInstance : MapInstanceType.BaseMapInstance);
                    mapinstance.IsAct4 = act4Maps.Contains(map.MapId);
                    mapinstance.ExpansionAct = expansionActs.GetValueOrDefault(map.MapId);
                    mapinstance.IsAct6OrLater = act6OrLaterMaps.Contains(map.MapId);

                    if (monsters.TryGetValue(map.MapId, out var monster))
                    {
                        mapinstance.LoadMonsters(monster, npcMonsters);
                    }

                    if (npcs.TryGetValue(map.MapId, out var npc))
                    {
                        mapinstance.LoadNpcs(npc, npcMonsters);

                        npc.ForEach(s =>
                        {
                            var bundle = mapinstance.GetNpcById(s.MapNpcId);
                            if (bundle == null)
                            {
                                return;
                            }

                            List<ShopItemDto> dtoShopItems = new List<ShopItemDto>();
                            NpcTalkDto? dialog = null;
                            var shopsOfNpc = shopDtos.Where(o => o.MapNpcId == s.MapNpcId).ToList();
                            if (shopsOfNpc.Count > 0)
                            {
                                var shopIds = shopsOfNpc.Select(sh => sh.ShopId).ToHashSet();
                                dtoShopItems = shopIds.SelectMany(id => shopItemsByShop[id]).ToList();
                                dialog = npcTalks.Find(o => o.DialogId == s.Dialog);
                            }
                            bundle.Value.InitializeShop(shopsOfNpc, dialog, dtoShopItems, itemProvider, shopSkills);
                            if (recipes.TryGetValue(s.MapNpcId, out var npcRecipes))
                            {
                                var npcBundle = bundle.Value;
                                npcBundle.Recipes = npcRecipes;
                            }
                        });
                    }
                    return mapinstance;
                });

            mapInstanceRegistry.SetAll(mapInstances);

            await Task.WhenAll(mapInstanceRegistry.GetAll().Select(s => s.StartLifeAsync()));
            await Task.WhenAll(mapInstanceRegistry.GetAll().Select(mapInstance => portals.TryGetValue(mapInstance.Map.MapId, out var portal) ? LoadPortalsAsync(mapInstance, portal) : Task.CompletedTask));
        }

        public MapInstance CreateMapInstance(Map.Map map, Guid guid, bool shopAllowed, MapInstanceType normalInstance)
        {
            return new MapInstance(map, guid, shopAllowed, normalInstance,
                loggerFactory.CreateLogger<MapInstance>(), logLanguage, clock,
                mapChangeService, sessionGroupFactory, sessionRegistry, ticks.Create(), time);
        }

        private async Task LoadPortalsAsync(MapInstance mapInstance, List<PortalDto> portals)
        {
            // A miniland entrance leads somewhere different for each player, so the miniland service hands it out.
            var portalList = await Task.WhenAll(portals.Where(p => p.Type != PortalType.Miniland).Select(GameObjectMapper.ToPortal).Select(portal =>
             {
                 portal.SourceMapInstanceId = mapInstance.MapInstanceId;
                 if (portal.DestinationMapInstanceId == default)
                 {
                     var destination = mapInstanceAccessorService.GetBaseMapById(portal.DestinationMapId);
                     if (destination == null)
                     {
                         return Task.FromResult(portal);
                     }
                     portal.DestinationMapInstanceId = destination.MapInstanceId;
                 }

                 return Task.FromResult(portal);
             }));

            mapInstance.Portals.AddRange(portalList);
        }
    }
}
