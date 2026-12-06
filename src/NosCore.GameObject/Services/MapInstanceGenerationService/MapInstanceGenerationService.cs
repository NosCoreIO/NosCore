//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Mapster;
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
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.PathFinder.Interfaces;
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
            IMapItemGenerationService mapItemGenerationService, IDao<MapNpcDto, int> mapNpcs,
            IDao<MapMonsterDto, int> mapMonsters, IDao<PortalDto, int> portalDao, IDao<ShopItemDto, int>? shopItems,
            ILoggerFactory loggerFactory, IMapInstanceRegistry mapInstanceRegistry,
            IMapInstanceAccessorService mapInstanceAccessorService,
            IClock clock, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IMapChangeService mapChangeService,
            ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry, IItemGenerationService itemProvider, IHeuristic distanceCalculator,
            NosCore.GameObject.Services.BattleService.IRandomProvider random,
            NosCore.GameObject.Services.BattleService.IMonsterAi monsterAi,
            NosCore.GameObject.Services.BattleService.IBuffService buffService,
            NosCore.GameObject.Services.BattleService.IRegenerationService regenerationService,
            NosCore.GameObject.Services.BattleService.IVitalityService vitalityService,
            NosCore.GameObject.Services.DigestionService.IDigestionService digestionService,
            NosCore.GameObject.Services.SpeedCalculationService.ISpeedCalculationService speedCalculationService,
            NosCore.GameObject.Services.BattleService.IBattleStatsProvider battleStatsProvider,
            NosCore.GameObject.Services.BattleService.IHeatService heatService,
            NosCore.GameObject.Services.MateService.IMateRevivalService mateRevivalService,
            List<MapTypeMapDto> mapTypeMaps,
            TimeProvider time,
            NosCore.GameObject.Services.MateService.IMateLoyaltyService mateLoyaltyService,
            NosCore.GameObject.Services.BattleService.ISummonService summonService,
            NosCore.GameObject.Services.BattleService.IMonsterModeService monsterModeService)
        : IMapInstanceGeneratorService
    {
        public Task AddMapInstanceAsync(MapInstance mapInstance, bool withMapPortals = true)
        {
            mapInstanceRegistry.Register(mapInstance.MapInstanceId, mapInstance);
            if (!withMapPortals)
            {
                return Task.CompletedTask;
            }

            return LoadPortalsAsync(mapInstance, portalDao.Where(s => s.SourceMapId == mapInstance.Map.MapId)?.ToList() ?? new List<PortalDto>());
        }

        public async Task RemoveMapAsync(Guid mapInstanceId)
        {
            if (mapInstanceRegistry.Unregister(mapInstanceId, out var mapInstance) && mapInstance != null)
            {
                await mapInstance.KickAsync();
                await mapInstance.DisposeAsync();
            }
        }

        private readonly ILogger<MapInstanceGeneratorService> _logger = loggerFactory.CreateLogger<MapInstanceGeneratorService>();

        public async Task InitializeAsync()
        {
            _logger.LogInformation(logLanguage[LogLanguageKey.LOADING_MAPINSTANCES]);
            var monsters = mapMonsters.LoadAll().GroupBy(u => u.MapId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var npcs = mapNpcs.LoadAll().GroupBy(u => u.MapId)
                .ToDictionary(group => group.Key, group => group.ToList());

            var recipeItems = recipeItemDtos.GroupBy(s => s.RecipeId).ToDictionary(s => s.Key, s => s.ToList());
            var recipes = recipeDtos.Where(s => s.MapNpcId != null).GroupBy(s => s.MapNpcId.GetValueOrDefault()).ToDictionary(s => s.Key, s => (IReadOnlyList<Recipe>)s.Select(r =>
            {
                var recipe = r.Adapt<Recipe>();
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

                var shopSkill = row.Adapt<ShopSkill>();
                shopSkill.Skill = skill;
                shopSkills.Add(shopSkill);
            }

            var portals = portalDao.LoadAll().GroupBy(s => s.SourceMapId).ToDictionary(x => x.Key, x => x.ToList());

            var mapsdic = maps.ToDictionary(x => x.MapId, x => Guid.NewGuid());
            var act4Maps = mapTypeMaps.Where(m => m.MapTypeId is MapTypeType.Act4 or MapTypeType.Act42)
                .Select(m => m.MapId).ToHashSet();
            var expansionActs = mapTypeMaps
                .Where(m => m.MapTypeId is MapTypeType.Act8 or MapTypeType.Act9 or MapTypeType.Act10)
                .GroupBy(m => m.MapId)
                .ToDictionary(g => g.Key, g => g.First().MapTypeId switch
                {
                    MapTypeType.Act8 => (byte)8,
                    MapTypeType.Act9 => (byte)9,
                    _ => (byte)10,
                });
            var mapInstances = maps.Adapt<List<Map.Map>>().ToDictionary(
                map => mapsdic[map.MapId],
                map =>
                {
                    var mapinstance = CreateMapInstance(map, mapsdic[map.MapId], map.ShopAllowed,
                        map.Arena != ArenaType.None ? MapInstanceType.ArenaInstance : MapInstanceType.BaseMapInstance);
                    mapinstance.IsAct4 = act4Maps.Contains(map.MapId);
                    mapinstance.ExpansionAct = expansionActs.GetValueOrDefault(map.MapId);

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
                                dtoShopItems = shopItems?.Where(si => shopIds.Contains(si.ShopId))?.ToList() ?? new List<ShopItemDto>();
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
            return new MapInstance(map, guid, shopAllowed, normalInstance, mapItemGenerationService,
                loggerFactory.CreateLogger<MapInstance>(), logLanguage, clock,
                mapChangeService, sessionGroupFactory, sessionRegistry, distanceCalculator, random, monsterAi, buffService, regenerationService, vitalityService, digestionService, speedCalculationService, battleStatsProvider, heatService, mateRevivalService, time, mateLoyaltyService, summonService, monsterModeService);
        }

        private async Task LoadPortalsAsync(MapInstance mapInstance, List<PortalDto> portals)
        {
            // A miniland entrance leads somewhere different for each player, so the miniland service hands it out.
            var portalList = await Task.WhenAll(portals.Where(p => p.Type != PortalType.Miniland).Adapt<List<Portal>>().Select(portal =>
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
