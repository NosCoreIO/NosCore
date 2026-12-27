//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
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
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs;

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
        private readonly IScriptVerbCatalog _verbs;
        private readonly IDao<MapMonsterDto, int> _mapMonsters;
        private readonly IDao<MapNpcDto, int> _mapNpcs;
        private readonly Lazy<IMapChangeService> _mapChangeService;
        private readonly IClock _clock;
        private readonly TimeProvider _time;
        private readonly IRandomProvider _random;
        private readonly IGameEventDispatcher _gameEvents;
        private readonly ITimeSpaceRunHostProvider _timeSpaceRunHosts;

        private static readonly Duration EmptyRunLifetime = Duration.FromMinutes(5);

        private readonly ConcurrentDictionary<Guid, ScriptedInstanceRun> _runsByRoom = new();
        private readonly ConcurrentDictionary<ScriptedInstanceRun, int> _ticksAsked = new();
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
            TimeProvider time,
            IRandomProvider random,
            IGameEventDispatcher gameEvents,
            IOptions<WorldConfiguration> worldConfiguration,
            ILogger<ScriptedInstanceService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IGameLanguageLocalizer gameLanguage,
            ITimeSpaceRunHostProvider timeSpaceRunHosts,
            IScriptVerbCatalog verbs)
        {
            _verbs = verbs;
            _timeSpaceRunHosts = timeSpaceRunHosts;
            _gameLanguage = gameLanguage;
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
            _time = time;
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

        public Task<ScriptedInstance?> GetRaidBySealAsync(short sealVNum) =>
            FindRaidAsync(raid => raid.RequiredItems.Any(s => s.VNum == sealVNum));

        public Task<ScriptedInstance?> GetRaidByAmuletAsync(short amuletVNum) =>
            FindRaidAsync(raid => raid.RequiredWorn?.VNum == amuletVNum);

        public async Task<IReadOnlyList<ScriptedInstanceDefinition>> GetRaidsByWinsResetItemAsync(short itemVNum)
        {
            var raids = new List<ScriptedInstanceDefinition>();
            await foreach (var entrance in FindRaidsAsync(raid => raid.WinsResetItem == itemVNum))
            {
                if (entrance.Definition is { } raid && raids.All(r => r.Id != raid.Id))
                {
                    raids.Add(raid);
                }
            }

            return raids;
        }

        private async Task<ScriptedInstance?> FindRaidAsync(Func<ScriptedInstanceDefinition, bool> matches)
        {
            await foreach (var entrance in FindRaidsAsync(matches))
            {
                return entrance;
            }

            return null;
        }

        private async IAsyncEnumerable<ScriptedInstance> FindRaidsAsync(Func<ScriptedInstanceDefinition, bool> matches)
        {
            foreach (var entrance in _byMap.Values.SelectMany(s => s).Where(s => s.Type == ScriptedInstanceType.Raid))
            {
                if (await LoadAsync(entrance) && entrance.Definition is { } raid && matches(raid))
                {
                    yield return entrance;
                }
            }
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

            return await InstantiateAsync(logic, instanceType, _timeSpaceRunHosts.For(entrance));
        }

        public async Task<IInstanceScript?> LoadScriptAsync(string script)
        {
            try
            {
                var loading = _scriptLoader.LoadAsync(script).WaitAsync(_scriptTimeout);

                // A script compiles on its first use, which can take seconds; a loaded one keeps the map.
                return loading.IsCompleted ? await loading : await MapExecutor.StepAwayAsync(() => loading);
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
                    mapInstance.LoadMonsters(await _mapMonsters.Where(m => m.MapId == room.InhabitedMapId).ToListAsync(), _npcMonsters);
                }

                if (room.MapNpcs.Count > 0)
                {
                    await LoadMapNpcsAsync(mapInstance, room);
                }

                // A room only has the portals its script spawns; its map's world exits would let a
                // player walk out without going through the run's own exit.
                await _mapInstanceGeneratorService.Value.AddMapInstanceAsync(mapInstance, withMapPortals: false);
                await mapInstance.StartLifeAsync();
                built[room.Key] = mapInstance;
            }

            var run = new ScriptedInstanceRun(host, logic, built, _npcMonsters, _random, _clock, _time,
                _sessionRegistry, _aggroService, _itemThrowService, _logger, _logLanguage, _gameLanguage, _scriptTimeout, _verbs);
            foreach (var id in run.Rooms.Values)
            {
                _runsByRoom[id] = run;
            }

            return run;
        }

        // The map's data often lists the same NPC several times over, so one per spot is kept.
        private async Task LoadMapNpcsAsync(MapInstance mapInstance, InstanceRoom room)
        {
            var npcs = (await _mapNpcs.Where(n => n.MapId == room.InhabitedMapId).ToListAsync())
                .Where(n => room.MapNpcs.Contains(n.VNum))
                .GroupBy(n => (n.VNum, n.MapX, n.MapY))
                .Select(g => g.OrderBy(n => n.MapNpcId).First())
                .ToList();
            mapInstance.LoadNpcs(npcs, _npcMonsters);
        }

        // A run that waits, such as one whose prize goes through a master server that does not answer, must not stop
        // the others.
        public Task TickAsync() => Task.WhenAll(_runsByRoom.Values.Distinct().Select(TickAsync));

        // Asked for again while it is still ticking, a run ticks once more when it is done rather than queueing each.
        private async Task TickAsync(ScriptedInstanceRun run)
        {
            var asked = _ticksAsked.AddOrUpdate(run, 1, (_, times) => times + 1);
            if (asked > 1)
            {
                return;
            }

            while (true)
            {
                try
                {
                    if (!await ClosedForBeingEmptyAsync(run, _clock.GetCurrentInstant()))
                    {
                        await run.TickAsync();
                    }
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_TICK_FAILED], run.Name);
                    NosCoreMetrics.RecordFailure(FailureBoundary.ScriptedInstance);
                }

                if (_ticksAsked.TryRemove(new KeyValuePair<ScriptedInstanceRun, int>(run, asked)))
                {
                    return;
                }

                asked = _ticksAsked[run];
            }
        }

        public ScriptedInstanceRun? GetRun(Guid mapInstanceId)
        {
            return _runsByRoom.TryGetValue(mapInstanceId, out var run) ? run : null;
        }

        public bool AreInOneRun(Guid mapInstanceId, Guid otherMapInstanceId) =>
            GetRun(mapInstanceId) is { } run && GetRun(otherMapInstanceId) == run;

        public short? TimeSpaceOf(Guid mapInstanceId) => GetRun(mapInstanceId)?.Host.TimeSpaceId;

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

            if (!run.IsVisitedBy(character))
            {
                await run.ExitReachedAsync(room.MapInstanceId);
            }

            return true;
        }

        public Task<bool> UseTeamPortalAsync(ClientSession session) =>
            session.Character.MapInstance is { } room && GetRun(room.MapInstanceId) is { } run
                ? run.CarryRoomAsync(session.Character)
                : Task.FromResult(false);

        public Task<bool> AskToStartAsync(ClientSession session, Portal wayOut) =>
            RunLeftThrough(session, wayOut) is { } run ? run.AskToStartAsync(session) : Task.FromResult(false);

        public Task<bool> ConfirmStartAsync(ClientSession session, Portal wayOut, Func<Task> letThrough) =>
            RunLeftThrough(session, wayOut) is { } run ? run.ConfirmStartAsync(session, letThrough) : Task.FromResult(false);

        private ScriptedInstanceRun? RunLeftThrough(ClientSession session, Portal wayOut) =>
            session.Character.MapInstance is { } room && wayOut.SourceMapInstanceId == room.MapInstanceId
                && GetRun(room.MapInstanceId) is { } run && run.Rooms.Values.Contains(wayOut.DestinationMapInstanceId)
                ? run
                : null;

        // The last player out closes a run, so a run still open with nobody inside was never reached
        // or was emptied some other way; left alone it would keep its rooms for the life of the server.
        private async Task<bool> ClosedForBeingEmptyAsync(ScriptedInstanceRun run, Instant now)
        {
            if (!IsEmpty(run))
            {
                run.EmptySince = null;
                return false;
            }

            run.EmptySince ??= now;
            return now - run.EmptySince >= EmptyRunLifetime && await DisposeIfEmptyAsync(run);
        }

        private bool IsEmpty(ScriptedInstanceRun run) =>
            run.Rooms.Values.All(id => !(_mapInstanceRegistry.GetById(id)?.Sessions.Count > 0));

        public async Task<bool> DisposeIfEmptyAsync(ScriptedInstanceRun run, ClientSession? leaving = null)
        {
            if (!run.TryCloseIfEmpty())
            {
                return false;
            }

            await RemoveRoomsAsync(run.Rooms.Values, leaving);
            await run.Host.ClosedAsync(run);
            return true;
        }

        private async Task RemoveRoomsAsync(IEnumerable<Guid> rooms, ClientSession? leaving = null)
        {
            foreach (var room in rooms)
            {
                _runsByRoom.TryRemove(room, out _);
                await _mapInstanceGeneratorService.Value.RemoveMapAsync(room, leaving);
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
