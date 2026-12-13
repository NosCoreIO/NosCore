//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ActProgressService;
using NosCore.GameObject.Mapping;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Core.I18N;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NodaTime;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.TimeSpaceExperienceService;
using NosCore.Algorithm.TimeSpaceScoreService;
using NosCore.Algorithm.TimeSpacePenaltyService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Messaging;
using NosCore.Packets.ServerPackets.Portals;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.MiniMap;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class ScriptedInstanceService : IScriptedInstanceService, ISingletonService
    {
        private static readonly IReadOnlyList<ScriptedInstance> None = [];

        private readonly Dictionary<short, List<ScriptedInstance>> _byMap;

        private readonly Lazy<IMapInstanceGeneratorService> _mapInstanceGeneratorService;
        private readonly IMapInstanceRegistry _mapInstanceRegistry;
        private readonly IInstanceScriptLoader _scriptLoader;
        private readonly ISessionRegistry _sessionRegistry;
        private readonly IAggroService _aggroService;
        private readonly IItemThrowService _itemThrowService;
        private readonly IDao<MapMonsterDto, int> _mapMonsters;
        private readonly IDao<MapNpcDto, int> _mapNpcs;
        private readonly Lazy<IMapChangeService> _mapChangeService;
        private readonly IClock _clock;
        private readonly IRandomProvider _random;
        private readonly IGameEventDispatcher _gameEvents;
        private readonly ITimeSpacePenaltyService _timeSpacePenaltyService;
        private readonly ITimeSpaceExperienceService _timeSpaceExperienceService;
        private readonly ITimeSpaceScoreService _timeSpaceScoreService;
        private readonly ILowLevelBoostService _lowLevelBoostService;
        private readonly IExperienceBonusService _experienceBonusService;
        private readonly IExperienceProgressionService _experienceProgression;
        private readonly ITimeSpaceRecordService _timeSpaceRecordService;
        private readonly IActProgressService _actProgressService;
        private readonly ITimeSpaceClearRewardService _clearRewardService;

        private readonly ConcurrentDictionary<Guid, ScriptedInstanceRun> _runsByRoom = new();
        private readonly Dictionary<short, MapDto> _mapsByVNum;
        private readonly INpcMonsterCatalog _npcMonsters;
        private readonly ILogger<ScriptedInstanceService> _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;
        private readonly IGameLanguageLocalizer _gameLanguage;
        private readonly TimeSpan _scriptTimeout;

        public ScriptedInstanceService(List<ScriptedInstanceDto> scriptedInstances,
            List<MapDto> maps,
            INpcMonsterCatalog npcMonsters,
            Lazy<IMapInstanceGeneratorService> mapInstanceGeneratorService,
            IMapInstanceRegistry mapInstanceRegistry,
            IInstanceScriptLoader scriptLoader,
            ISessionRegistry sessionRegistry,
            IAggroService aggroService,
            IItemThrowService itemThrowService,
            IDao<MapMonsterDto, int> mapMonsters,
            IDao<MapNpcDto, int> mapNpcs,
            Lazy<IMapChangeService> mapChangeService,
            IClock clock,
            IRandomProvider random,
            IGameEventDispatcher gameEvents,
            IOptions<WorldConfiguration> worldConfiguration,
            ILogger<ScriptedInstanceService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IGameLanguageLocalizer gameLanguage,
            ITimeSpacePenaltyService timeSpacePenaltyService,
            ITimeSpaceExperienceService timeSpaceExperienceService,
            ITimeSpaceScoreService timeSpaceScoreService,
            ILowLevelBoostService lowLevelBoostService,
            IExperienceBonusService experienceBonusService,
            IExperienceProgressionService experienceProgression,
            ITimeSpaceRecordService timeSpaceRecordService, IActProgressService actProgressService,
            ITimeSpaceClearRewardService clearRewardService)
        {
            _clearRewardService = clearRewardService;
            _gameLanguage = gameLanguage;
            _timeSpacePenaltyService = timeSpacePenaltyService;
            _timeSpaceExperienceService = timeSpaceExperienceService;
            _timeSpaceScoreService = timeSpaceScoreService;
            _lowLevelBoostService = lowLevelBoostService;
            _experienceBonusService = experienceBonusService;
            _experienceProgression = experienceProgression;
            _timeSpaceRecordService = timeSpaceRecordService;
            _actProgressService = actProgressService;
            _scriptTimeout = worldConfiguration.Value.InstanceScriptTimeout;
            _gameEvents = gameEvents;
            _mapInstanceGeneratorService = mapInstanceGeneratorService;
            _mapInstanceRegistry = mapInstanceRegistry;
            _scriptLoader = scriptLoader;
            _sessionRegistry = sessionRegistry;
            _aggroService = aggroService;
            _itemThrowService = itemThrowService;
            _mapMonsters = mapMonsters;
            _mapNpcs = mapNpcs;
            _mapChangeService = mapChangeService;
            _clock = clock;
            _random = random;
            _logger = logger;
            _logLanguage = logLanguage;
            _mapsByVNum = maps.GroupBy(s => s.MapId).ToDictionary(s => s.Key, s => s.First());
            _npcMonsters = npcMonsters;

            _byMap = scriptedInstances
                .Select(GameObjectMapper.ToScriptedInstance)
                .GroupBy(s => s.MapId)
                .ToDictionary(s => s.Key, s => s.OrderBy(o => o.PositionY).ThenBy(o => o.PositionX).ToList());
        }

        public async Task<bool> LoadAsync(ScriptedInstance entrance)
        {
            if (entrance.Logic != null)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(entrance.Script))
            {
                return false;
            }

            entrance.Logic = await LoadScriptAsync(entrance.Script);
            return entrance.Logic != null;
        }

        public async Task<ScriptedInstance?> GetRaidBySealAsync(short sealVNum)
        {
            foreach (var entrance in _byMap.Values.SelectMany(s => s).Where(s => s.Type == ScriptedInstanceType.Raid))
            {
                if (await LoadAsync(entrance) && entrance.Definition?.RequiredItems.Any(s => s.VNum == sealVNum) == true)
                {
                    return entrance;
                }
            }

            return null;
        }

        public IReadOnlyList<ScriptedInstance> GetByMap(short mapId)
        {
            return _byMap.TryGetValue(mapId, out var entrances) ? entrances : None;
        }

        public ScriptedInstance? GetAt(short mapId, short positionX, short positionY)
        {
            return GetByMap(mapId)
                .FirstOrDefault(s => s.PositionX == positionX && s.PositionY == positionY);
        }

        public ScriptedInstance? GetNear(short mapId, short positionX, short positionY)
        {
            return GetByMap(mapId)
                .Where(s => Math.Abs(s.PositionX - positionX) <= 1 && Math.Abs(s.PositionY - positionY) <= 1)
                .OrderBy(s => Math.Abs(s.PositionX - positionX) + Math.Abs(s.PositionY - positionY))
                .FirstOrDefault();
        }

        public async Task<ScriptedInstanceRun?> InstantiateAsync(ScriptedInstance entrance)
        {
            if (!await LoadAsync(entrance) || entrance.Logic is not { } logic)
            {
                return null;
            }

            var instanceType = entrance.Type == ScriptedInstanceType.TimeSpace
                ? MapInstanceType.TimeSpaceInstance
                : MapInstanceType.RaidInstance;

            return await InstantiateAsync(logic, instanceType, new TimeSpaceRunHost(entrance, _mapChangeService, _gameEvents, _timeSpacePenaltyService,
                _timeSpaceExperienceService, _timeSpaceScoreService, _lowLevelBoostService, _experienceBonusService, _experienceProgression, _timeSpaceRecordService, _clearRewardService, _actProgressService, _logger, _logLanguage));
        }

        public async Task<IInstanceScript?> LoadScriptAsync(string script)
        {
            try
            {
                return await _scriptLoader.LoadAsync(script).WaitAsync(_scriptTimeout);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_UNREADABLE], script);
                NosCoreMetrics.RecordFailure(FailureBoundary.Script);
                return null;
            }
        }

        public async Task<ScriptedInstanceRun?> InstantiateAsync(IInstanceScript logic, MapInstanceType instanceType,
            IInstanceRunHost host)
        {
            var rooms = logic.Definition.Rooms;
            if (rooms.Count == 0)
            {
                return null;
            }

            var built = new Dictionary<int, MapInstance>();
            foreach (var room in rooms)
            {
                if (!_mapsByVNum.TryGetValue(room.VNum, out var map))
                {
                    _logger.LogError(
                        _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MAP_MISSING],
                        host.Name, room.VNum);
                    await RemoveRoomsAsync(built.Values.Select(s => s.MapInstanceId));
                    return null;
                }

                var id = Guid.NewGuid();
                var mapInstance = _mapInstanceGeneratorService.Value.CreateMapInstance(
                    GameObjectMapper.ToMap(map), id, false, instanceType);
                mapInstance.MapIndexX = room.IndexX;
                mapInstance.MapIndexY = room.IndexY;
                mapInstance.ShownMapId = room.ShownMapId;
                if (instanceType == MapInstanceType.RaidInstance)
                {
                    mapInstance.RaidNumber = logic.Definition.Id;
                }
                if (room.KeepsMapMonsters)
                {
                    mapInstance.LoadMonsters(_mapMonsters.Where(m => m.MapId == room.VNum)?.ToList() ?? [], _npcMonsters);
                }

                if (room.MapNpcs.Count > 0)
                {
                    LoadMapNpcs(mapInstance, room);
                }

                // A room only has the portals its script spawns; its map's world exits would let a
                // player walk out without going through the run's own exit.
                await _mapInstanceGeneratorService.Value.AddMapInstanceAsync(mapInstance, withMapPortals: false);
                await mapInstance.StartLifeAsync();
                built[room.Key] = mapInstance;
            }

            var run = new ScriptedInstanceRun(host, logic, built, _npcMonsters, _random, _clock,
                _sessionRegistry, _aggroService, _itemThrowService, _logger, _logLanguage, _gameLanguage, _scriptTimeout);
            foreach (var id in run.Rooms.Values)
            {
                _runsByRoom[id] = run;
            }

            return run;
        }

        // The map's data often lists the same NPC several times over, so one per spot is kept.
        private void LoadMapNpcs(MapInstance mapInstance, InstanceRoom room)
        {
            var npcs = (_mapNpcs.Where(n => n.MapId == room.VNum)?.ToList() ?? [])
                .Where(n => room.MapNpcs.Contains(n.VNum))
                .GroupBy(n => (n.VNum, n.MapX, n.MapY))
                .Select(g => g.OrderBy(n => n.MapNpcId).First())
                .ToList();
            mapInstance.LoadNpcs(npcs, _npcMonsters);
        }

        public async Task TickAsync()
        {
            foreach (var run in _runsByRoom.Values.Distinct().ToList())
            {
                try
                {
                    await run.TickAsync();
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_TICK_FAILED], run.Name);
                    NosCoreMetrics.RecordFailure(FailureBoundary.ScriptedInstance);
                }
            }
        }

        public ScriptedInstanceRun? GetRun(Guid mapInstanceId)
        {
            return _runsByRoom.TryGetValue(mapInstanceId, out var run) ? run : null;
        }

        public async Task<bool> UseExitAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.MapInstance is not { } room || GetRun(room.MapInstanceId) is not { } run)
            {
                return false;
            }

            bool Near(Portal portal) =>
                Math.Max(Math.Abs(portal.SourceX - character.PositionX), Math.Abs(portal.SourceY - character.PositionY)) <= 2;

            if (room.Portals.Any(s => ScriptedInstanceRun.IsWayOut(s) && Near(s)))
            {
                await run.LeaveAsync(session);
                return true;
            }

            if (!room.Portals.Any(s => s.Type == PortalType.TsEnd && Near(s)))
            {
                return false;
            }

            await run.ExitReachedAsync(room.MapInstanceId);
            return true;
        }

        public Task<bool> UseTeamPortalAsync(ClientSession session) =>
            session.Character.MapInstance is { } room && GetRun(room.MapInstanceId) is { } run
                ? run.CarryRoomAsync(session.Character)
                : Task.FromResult(false);

        public Task<bool> AskToStartAsync(ClientSession session, Portal wayOut) =>
            RunLeftThrough(session, wayOut) is { } run ? run.AskToStartAsync(session) : Task.FromResult(false);

        public Task<bool> ConfirmStartAsync(ClientSession session, Portal wayOut) =>
            RunLeftThrough(session, wayOut) is { } run ? run.ConfirmStartAsync(session) : Task.FromResult(false);

        private ScriptedInstanceRun? RunLeftThrough(ClientSession session, Portal wayOut) =>
            session.Character.MapInstance is { } room && wayOut.SourceMapInstanceId == room.MapInstanceId
                && GetRun(room.MapInstanceId) is { } run && run.Rooms.Values.Contains(wayOut.DestinationMapInstanceId)
                ? run
                : null;

        public async Task<bool> DisposeIfEmptyAsync(ScriptedInstanceRun run)
        {
            foreach (var id in run.Rooms.Values)
            {
                if (_mapInstanceRegistry.GetById(id)?.Sessions.Count > 0)
                {
                    return false;
                }
            }

            // Removing a room sends anyone who walked in since the count above back out, so
            // the count may be stale; what must not happen is two callers tearing down one run.
            if (!run.TryClose())
            {
                return false;
            }

            await RemoveRoomsAsync(run.Rooms.Values);
            return true;
        }

        private async Task RemoveRoomsAsync(IEnumerable<Guid> rooms)
        {
            foreach (var room in rooms)
            {
                _runsByRoom.TryRemove(room, out _);
                await _mapInstanceGeneratorService.Value.RemoveMapAsync(room);
            }
        }

        // Only raids with a script get a gate; the rest would have nothing to start.
        public IEnumerable<GpPacket> GenerateRaidGates(short mapId)
        {
            return GetByMap(mapId)
                .Where(s => s.Type == ScriptedInstanceType.Raid && !string.IsNullOrWhiteSpace(s.Script))
                .Select(s => new GpPacket
                {
                    SourceX = s.PositionX,
                    SourceY = s.PositionY,
                    MapId = mapId,
                    PortalType = PortalType.Raid,
                    PortalId = s.ScriptedInstanceId
                });
        }

        public IEnumerable<WpPacket> GenerateWp(short mapId, byte level, IReadOnlySet<short> completedTimeSpaces)
        {
            return GetByMap(mapId)
                .Where(s => s.Type == ScriptedInstanceType.TimeSpace)
                .Select(s => new WpPacket
                {
                    PositionX = s.PositionX,
                    PositionY = s.PositionY,
                    ScriptedInstanceId = s.ScriptedInstanceId,
                    PortalType = (s.IsHeroic, s.TimeSpaceId is { } id && completedTimeSpaces.Contains(id)) switch
                    {
                        (true, true) => WpPortalType.HeroTsDone,
                        (true, false) => WpPortalType.HeroTs,
                        (false, true) => WpPortalType.NormalTsDone,
                        _ when level >= s.LevelMinimum => WpPortalType.NormalTsReachable,
                        _ => WpPortalType.NormalTs
                    },
                    LevelMinimum = s.LevelMinimum,
                    LevelMaximum = s.LevelMaximum
                });
        }
    }
}
