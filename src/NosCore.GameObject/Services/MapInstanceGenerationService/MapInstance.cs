//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Networking;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public class MapInstance : IBroadcastable, IDisposable, IAsyncDisposable
    {
        public short MaxPacketsBuffer { get; } = 250;
        private readonly ILogger<MapInstance> _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;

        private readonly Lock _sleepLock = new();
        private bool _isSleeping;
        private bool _isSleepingRequest;
        private Instant _lastUnregister;
        private ConcurrentDictionary<int, MonsterComponentBundle> _monsters;

        private ConcurrentDictionary<int, NpcComponentBundle> _npcs;

        private readonly MapItemSystem _mapItemSystem;

        public ConcurrentDictionary<Guid, MapDesignObject> MapDesignObjects = new();

        private readonly IClock _clock;
        private readonly IMapChangeService _mapChangeService;
        private readonly ISessionRegistry _sessionRegistry;

        public MapWorld EcsWorld { get; }

        public MapExecutor Executor { get; } = new();

        // The rooms of one run share a door, so that a player walking from one to the next keeps them all open.
        public MapDoor Door { get; set; } = new();

        private readonly MapLifeLoop _life;

        public MapInstance(Map.Map map, Guid guid, bool shopAllowed, MapInstanceType type,
            ILogger<MapInstance> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock, IMapChangeService mapChangeService,
            ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry,
            MapTickSchedule? ticks = null, TimeProvider? time = null)
        {
            LastPackets = new ConcurrentQueue<IPacket>();
            XpRate = 1;
            DropRate = 1;
            ShopAllowed = shopAllowed;
            Kind = InstanceKind.Of(type);
            Map = map;
            MapInstanceId = guid;
            Portals = new List<Portal>();
            _monsters = new ConcurrentDictionary<int, MonsterComponentBundle>();
            _npcs = new ConcurrentDictionary<int, NpcComponentBundle>();
            _mapItemSystem = new MapItemSystem();
            _isSleeping = true;
            _clock = clock;
            _lastUnregister = _clock.GetCurrentInstant().Plus(Duration.FromMinutes(-1));
            Sessions = sessionGroupFactory.Create();
            _logger = logger;
            _logLanguage = logLanguage;
            _mapChangeService = mapChangeService;
            _sessionRegistry = sessionRegistry;
            EcsWorld = new MapWorld(clock, Executor);
            Time = time ?? TimeProvider.System;
            _life = new MapLifeLoop(this, ticks ?? MapTickSchedule.None, clock, logger, logLanguage);
        }

        public Task StartLifeAsync() => _life.StartAsync();

        public int MonsterCount => _monsters.Count;

        public TimeProvider Time { get; }

        public int MapItemCount => _mapItemSystem.Count(EcsWorld);

        public IEnumerable<MapItemComponentBundle> GetMapItemBundles()
        {
            return _mapItemSystem.GetAll(EcsWorld)
                .Select(entity => new MapItemComponentBundle(entity, EcsWorld));
        }

        public MapItemComponentBundle? TryGetMapItem(long visualId)
        {
            return _mapItemSystem.Find(EcsWorld, visualId) is { } entity
                ? new MapItemComponentBundle(entity, EcsWorld)
                : null;
        }

        // Only one of several callers racing for the same item gets true.
        public bool TryRemoveMapItem(long visualId)
        {
            return _mapItemSystem.Find(EcsWorld, visualId) is { } entity && EcsWorld.DestroyEntity(entity);
        }

        // A map with somebody on it is never asleep, whatever order a leaver's request to sleep
        // and an arrival's wake-up came in.
        public bool IsSleeping
        {
            get
            {
                lock (_sleepLock)
                {
                    if (Sessions.Count > 0)
                    {
                        _isSleeping = false;
                        _isSleepingRequest = false;
                        return false;
                    }

                    if (!_isSleepingRequest || _isSleeping || (_lastUnregister.Plus(Duration.FromSeconds(30)) >= _clock.GetCurrentInstant()))
                    {
                        return _isSleeping;
                    }

                    _isSleeping = true;
                    _isSleepingRequest = false;
                    return true;
                }
            }
            set
            {
                lock (_sleepLock)
                {
                    if (value)
                    {
                        _isSleepingRequest = true;
                    }
                    else
                    {
                        _isSleeping = false;
                        _isSleepingRequest = false;
                    }
                }

                if (!value)
                {
                    _life.KeepPace();
                }
            }
        }

        public int DropRate { get; set; }

        public Map.Map Map { get; set; }

        public Guid MapInstanceId { get; set; }

        public InstanceKind Kind { get; private set; }

        public MapInstanceType MapInstanceType
        {
            get => Kind.Type;
            set => Kind = InstanceKind.Of(value);
        }

        public MapType MapType => Kind.ShownMapType ?? Map.MapType;

        // Every player on the map may attack any player outside their group.
        public bool IsPvp { get; set; }

        // Monsters neither move nor attack, but can still be hit.
        public bool MonstersStandStill { get; set; }

        // Only players act here while a talk that stops the room is open.
        public bool OnlyPlayersAct { get; set; }

        // What the monsters' blows here keep of their damage.
        public int MonsterDamagePercent { get; set; } = 100;

        // Glacernon: angels and demons fight each other here, and nobody else.
        public bool IsAct4 { get; set; }

        public bool PlayersCompete => IsPvp || IsAct4 || Kind.PlayersCompete;

        // Acts 8, 9 and 10, whose monsters some cards hit harder; 0 anywhere else.
        public byte ExpansionAct { get; set; }

        // The Land of Life and the Land of Death keep the ordinary level gap.
        public bool IsAct6OrLater { get; set; }

        public byte MapIndexX { get; set; }

        public byte MapIndexY { get; set; }

        // The id c_map names when the client knows this map by another id than its grid's.
        public short? ShownMapId { get; set; }

        // The raid number of the run a raid room belongs to, as raid seals and raid cards name it.
        public short? RaidNumber { get; set; }

        public IEnumerable<MonsterComponentBundle> EnumerateMonsters() => _monsters.EnumerateValues();

        public IEnumerable<NpcComponentBundle> EnumerateNpcs() => _npcs.EnumerateValues();

        public List<Portal> Portals { get; set; }

        public ConcurrentDictionary<int, MapButton> Buttons { get; } = new();

        public bool ShopAllowed { get; }

        public int XpRate { get; set; }

        private readonly Lock _summonLock = new();

        // An id is never handed out twice: a client still playing a death would take the newcomer
        // of the same id off the screen with it.
        private int _lastMonsterId;

        private int _lastNpcId;

        public ISessionGroup Sessions { get; set; }

        // Whichever way a player leaves, by another map or by logging out, an emptied map falls asleep after a while.
        public bool RemoveSession(IChannel channel)
        {
            if (!Sessions.Remove(channel))
            {
                return false;
            }

            _lastUnregister = _clock.GetCurrentInstant();
            if (Sessions.Count == 0)
            {
                IsSleeping = true;
            }

            return true;
        }

        public ConcurrentQueue<IPacket> LastPackets { get; }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public Task KickAsync()
        {
            return KickAsync(_ => true);
        }

        public async Task KickAsync(Func<PlayerComponentBundle, bool> filter, IPacket? notice = null)
        {
            var sessions = _sessionRegistry.GetClientSessionsByMapInstance(MapInstanceId)
                .WherePlayer(p => !p.IsDisconnecting && filter(p))
                .ToList();

            await sessions.ForEachPlayerAsync((session, character) =>
                (notice == null
                    ? _mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY)
                    : _mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY, notice)));
        }

        public void LoadMonsters(List<MapMonsterDto> monsters, INpcMonsterCatalog npcMonsters)
        {
            var entries = new Dictionary<int, MonsterComponentBundle>();
            foreach (var x in monsters)
            {
                if (npcMonsters.GetNpcMonster(x.VNum) is not { } npcMonster)
                {
                    continue;
                }

                var (homeX, homeY) = WalkerHome(npcMonster.CanWalk && npcMonster.Speed > 0, x.MapX, x.MapY);
                var entity = EcsWorld.CreateMonster(
                    x.MapMonsterId,
                    npcMonster,
                    this,
                    homeX, homeY, x.Direction,
                    homeX, homeY,
                    npcMonster.CanWalk, npcMonster.IsHostile, x.IsDisabled);
                var monster = new MonsterComponentBundle(entity, EcsWorld);
                if (x.Dialog is { } dialog)
                {
                    monster.Dialog = dialog;
                }

                entries[x.MapMonsterId] = monster;
            }
            _monsters = new ConcurrentDictionary<int, MonsterComponentBundle>(entries);
            _lastMonsterId = entries.Keys.DefaultIfEmpty().Max();
        }

        // The grid can have grown a wall where a walker was recorded; one left there could never take a
        // step, so it lives around the closest open cell instead.
        private (short X, short Y) WalkerHome(bool walks, short x, short y) =>
            walks && !Map.IsWalkable(x, y) && Map.NearestWalkableCell(x, y, GameObject.Map.Map.WanderLimit) is { } open ? open : (x, y);

        // A monster brought in while the map runs; it stays down once killed. It notices players as its kind does
        // unless told otherwise.
        public MonsterComponentBundle SpawnMonster(NpcMonsterDto npcMonster, short positionX, short positionY, bool isMoving,
            bool? isHostile = null)
        {
            lock (_summonLock)
            {
                var monsterId = ++_lastMonsterId;
                var entity = EcsWorld.CreateMonster(
                    monsterId,
                    npcMonster,
                    this,
                    positionX, positionY, 0,
                    positionX, positionY,
                    isMoving && npcMonster.CanWalk, isHostile ?? npcMonster.IsHostile, false, respawns: false);
                var monster = new MonsterComponentBundle(entity, EcsWorld);
                _monsters[monsterId] = monster;
                return monster;
            }
        }

        public void LoadNpcs(List<MapNpcDto> npcs, INpcMonsterCatalog npcMonsters)
        {
            var entries = new Dictionary<int, NpcComponentBundle>();
            foreach (var x in npcs)
            {
                if (npcMonsters.GetNpcMonster(x.VNum) is not { } npcMonster)
                {
                    continue;
                }

                var (homeX, homeY) = WalkerHome(x.IsMoving && npcMonster.Speed > 0, x.MapX, x.MapY);
                var entity = EcsWorld.CreateNpc(
                    x.MapNpcId,
                    npcMonster,
                    this,
                    homeX, homeY, x.Direction,
                    homeX, homeY,
                    x.IsMoving, x.IsDisabled, x.Dialog, x.Effect, x.EffectDelay,
                    null, respawnsAnywhere: x.RespawnsAnywhere);
                entries[x.MapNpcId] = new NpcComponentBundle(entity, EcsWorld);
            }
            _npcs = new ConcurrentDictionary<int, NpcComponentBundle>(entries);
            _lastNpcId = entries.Keys.DefaultIfEmpty().Max();
        }

        // Placed and summoned NPCs stay down once killed.
        public NpcComponentBundle PlaceNpc(NpcMonsterDto npcMonster, short x, short y)
        {
            lock (_summonLock)
            {
                var id = ++_lastNpcId;
                var entity = EcsWorld.CreateNpc(id, npcMonster, this, x, y, 0, x, y,
                    false, false, null, 0, 0, null, respawns: false);
                var npc = new NpcComponentBundle(entity, EcsWorld);
                _npcs[id] = npc;
                return npc;
            }
        }

        public MonsterComponentBundle SummonMonster(NpcMonsterDto npcMonster, short x, short y, bool isHostile, byte direction = 0)
        {
            lock (_summonLock)
            {
                var id = ++_lastMonsterId;
                var entity = EcsWorld.CreateMonster(id, npcMonster, this, x, y, direction, x, y,
                    npcMonster.CanWalk, isHostile, false);
                var monster = new MonsterComponentBundle(entity, EcsWorld);
                _monsters[id] = monster;
                return monster;
            }
        }

        public bool RemoveMonster(MonsterComponentBundle monster) =>
            _monsters.TryRemove((int)monster.VisualId, out _) && EcsWorld.DestroyEntity(monster.Entity);

        public NpcComponentBundle SummonNpc(NpcMonsterDto npcMonster, short x, short y, bool isMoving = false)
        {
            lock (_summonLock)
            {
                var id = ++_lastNpcId;
                var entity = EcsWorld.CreateNpc(id, npcMonster, this, x, y, 0, x, y, isMoving, false, null, 0, 0, null,
                    respawns: false);
                var npc = new NpcComponentBundle(entity, EcsWorld);
                _npcs[id] = npc;
                return npc;
            }
        }

        public bool RemoveNpc(NpcComponentBundle npc) =>
            _npcs.TryRemove((int)npc.VisualId, out _) && EcsWorld.DestroyEntity(npc.Entity);

        public NpcComponentBundle? GetNpcById(int mapNpcId) =>
            _npcs.TryGetValue(mapNpcId, out var n) ? n : null;

        public MonsterComponentBundle? GetMonsterById(int mapMonsterId) =>
            _monsters.TryGetValue(mapMonsterId, out var m) ? m : null;

        public NpcComponentBundle? FindNpc(Func<NpcComponentBundle, bool> predicate)
        {
            foreach (var n in _npcs.Values)
            {
                if (predicate(n)) return n;
            }
            return null;
        }

        public MonsterComponentBundle? FindMonster(Func<MonsterComponentBundle, bool> predicate)
        {
            foreach (var m in _monsters.Values)
            {
                if (predicate(m)) return m;
            }
            return null;
        }

        public void LogEntityFailure(Exception e, string what, long id)
        {
            NosCoreMetrics.RecordFailure(FailureBoundary.MapEntity);
            _logger.LogError(e, _logLanguage[LogLanguageKey.ENTITY_LIFE_TICK_FAILED], what, id, Map.MapId);
        }

        public async ValueTask DisposeAsync()
        {
            await DisposeCoreAsync();
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            DisposeCoreAsync().GetAwaiter().GetResult();
        }

        private async Task DisposeCoreAsync()
        {
            await _life.StopAsync();
            await Executor.CloseAsync();
            EcsWorld.Dispose();
        }
    }
}
