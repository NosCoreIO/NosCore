//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.DigestionService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.PathFinder.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public class MapInstance : IBroadcastable, IDisposable, IAsyncDisposable
    {
        public short MaxPacketsBuffer { get; } = 250;
        private readonly ILogger<MapInstance> _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;

        private readonly IMapItemGenerationService _mapItemGenerationService;
        private readonly Lock _sleepLock = new();
        private readonly Lock _spawnLock = new();
        private bool _isSleeping;
        private bool _isSleepingRequest;
        private ConcurrentDictionary<int, MonsterComponentBundle> _monsters;

        private ConcurrentDictionary<int, NpcComponentBundle> _npcs;

        private readonly MapItemSystem _mapItemSystem;

        public ConcurrentDictionary<Guid, MapDesignObject> MapDesignObjects = new();

        private readonly IClock _clock;
        private readonly IMapChangeService _mapChangeService;
        private readonly ISessionRegistry _sessionRegistry;
        private readonly IRandomProvider _random;
        private readonly MapTickSchedule _ticks;

        public MapWorld EcsWorld { get; }

        public MapExecutor Executor { get; } = new();

        private bool _reportedAwake;

        public MapInstance(Map.Map map, Guid guid, bool shopAllowed, MapInstanceType type,
            IMapItemGenerationService mapItemGenerationService, ILogger<MapInstance> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock, IMapChangeService mapChangeService,
            ISessionGroupFactory sessionGroupFactory, ISessionRegistry sessionRegistry, IRandomProvider random,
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
            LastUnregister = _clock.GetCurrentInstant().Plus(Duration.FromMinutes(-1));
            Sessions = sessionGroupFactory.Create();
            _mapItemGenerationService = mapItemGenerationService;
            _logger = logger;
            _logLanguage = logLanguage;
            _mapChangeService = mapChangeService;
            _sessionRegistry = sessionRegistry;
            _random = random;
            _ticks = ticks ?? MapTickSchedule.None;
            EcsWorld = new MapWorld(clock, Executor);
            Time = time ?? TimeProvider.System;
        }

        public Instant LastUnregister { get; set; }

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

                    if (!_isSleepingRequest || _isSleeping || (LastUnregister.Plus(Duration.FromSeconds(30)) >= _clock.GetCurrentInstant()))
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

        // Glacernon: angels and demons fight each other here, and nobody else.
        public bool IsAct4 { get; set; }

        // Acts 8, 9 and 10, whose monsters some cards hit harder; 0 anywhere else.
        public byte ExpansionAct { get; set; }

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

        private readonly Lock _lifeLock = new();
        private readonly Lock _summonLock = new();
        private CancellationTokenSource? _lifeCts;
        private Task? _lifeLoop;

        public ISessionGroup Sessions { get; set; }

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

        public async Task KickAsync(Func<ClientSession, bool> filter, IPacket? notice = null)
        {
            var sessions = _sessionRegistry.GetClientSessionsByMapInstance(MapInstanceId)
                .Where(s => s.HasPlayerEntity && !s.Character.IsDisconnecting && filter(s))
                .ToList();

            foreach (var session in sessions)
            {
                var character = session.Character;
                await (notice == null
                    ? _mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY)
                    : _mapChangeService.ChangeMapAsync(session, character.MapId, character.MapX, character.MapY, notice));
            }
        }

        public MapItemComponentBundle? PutItem(short amount, IItemInstance inv, ClientSession session)
        {
            var random2 = Guid.NewGuid();
            var possibilities = new List<(short X, short Y)>();

            for (short x = -1; x < 2; x++)
            {
                for (short y = -1; y < 2; y++)
                {
                    possibilities.Add((x, y));
                }
            }

            short mapX = 0;
            short mapY = 0;
            var niceSpot = false;
            var orderedPossibilities = possibilities.OrderBy(_ => _random.Next(0, 100)).ToList();
            for (var i = 0; (i < orderedPossibilities.Count) && !niceSpot; i++)
            {
                mapX = (short)(session.Character.PositionX + orderedPossibilities[i].X);
                mapY = (short)(session.Character.PositionY + orderedPossibilities[i].Y);
                if (Map.IsBlockedZone(session.Character.PositionX, session.Character.PositionY, mapX, mapY))
                {
                    continue;
                }

                niceSpot = true;
            }

            if (!niceSpot)
            {
                return null;
            }

            if ((amount <= 0) || (amount > inv.Amount))
            {
                return null;
            }

            var newItemInstance = (IItemInstance)inv.Clone();
            newItemInstance.Id = random2;
            newItemInstance.Amount = amount;
            var droppedItem = _mapItemGenerationService.Create(this, newItemInstance, mapX, mapY);
            inv.Amount -= amount;
            if (inv.Amount == 0)
            {
                session.Character.Inventory.DeleteById(inv.Id);
            }

            return droppedItem;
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

                var entity = EcsWorld.CreateMonster(
                    x.MapMonsterId,
                    npcMonster,
                    this,
                    x.MapX, x.MapY, x.Direction,
                    x.MapX, x.MapY,
                    npcMonster.CanWalk, npcMonster.IsHostile, x.IsDisabled);
                entries[x.MapMonsterId] = new MonsterComponentBundle(entity, EcsWorld);
            }
            _monsters = new ConcurrentDictionary<int, MonsterComponentBundle>(entries);
        }

        // A monster brought in while the map runs; it stays down once killed. It notices players as its kind does
        // unless told otherwise.
        public MonsterComponentBundle SpawnMonster(NpcMonsterDto npcMonster, short positionX, short positionY, bool isMoving,
            bool? isHostile = null)
        {
            lock (_spawnLock)
            {
                var monsterId = _monsters.IsEmpty ? 1 : _monsters.Keys.Max() + 1;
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

                var entity = EcsWorld.CreateNpc(
                    x.MapNpcId,
                    npcMonster,
                    this,
                    x.MapX, x.MapY, x.Direction,
                    x.MapX, x.MapY,
                    x.IsMoving, x.IsDisabled, x.Dialog, x.Effect, x.EffectDelay,
                    null);
                entries[x.MapNpcId] = new NpcComponentBundle(entity, EcsWorld);
            }
            _npcs = new ConcurrentDictionary<int, NpcComponentBundle>(entries);
        }

        // Placed and summoned NPCs stay down once killed.
        public NpcComponentBundle PlaceNpc(NpcMonsterDto npcMonster, short x, short y)
        {
            lock (_summonLock)
            {
                var id = _npcs.IsEmpty ? 1 : _npcs.Keys.Max() + 1;
                var entity = EcsWorld.CreateNpc(id, npcMonster, this, x, y, 0, x, y,
                    false, false, null, 0, 0, null, respawns: false);
                var npc = new NpcComponentBundle(entity, EcsWorld);
                _npcs[id] = npc;
                return npc;
            }
        }

        public MonsterComponentBundle SummonMonster(NpcMonsterDto npcMonster, short x, short y, bool isHostile)
        {
            lock (_summonLock)
            {
                var id = _monsters.IsEmpty ? 1 : _monsters.Keys.Max() + 1;
                var entity = EcsWorld.CreateMonster(id, npcMonster, this, x, y, 0, x, y,
                    npcMonster.CanWalk, isHostile, false);
                var monster = new MonsterComponentBundle(entity, EcsWorld);
                _monsters[id] = monster;
                return monster;
            }
        }

        public bool RemoveMonster(MonsterComponentBundle monster) =>
            _monsters.TryRemove((int)monster.VisualId, out _) && EcsWorld.DestroyEntity(monster.Entity);

        public NpcComponentBundle SummonNpc(NpcMonsterDto npcMonster, short x, short y)
        {
            lock (_summonLock)
            {
                var id = _npcs.IsEmpty ? 1 : _npcs.Keys.Max() + 1;
                var entity = EcsWorld.CreateNpc(id, npcMonster, this, x, y, 0, x, y, false, false, null, 0, 0, null,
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

        public List<IPacket> GetMapItems(RegionType language)
        {
            var packets = new List<IPacket>();
            // TODO: Parallelize getting of items of mapinstance
            Portals.ForEach(s => packets.Add(s.GenerateGp()));
            packets.AddRange(Buttons.Values.Select(button => button.GenerateIn()));

            foreach (var s in _monsters.EnumerateValues())
            {
                if (!s.IsAlive)
                {
                    continue;
                }

                packets.Add(s.GenerateIn(SpawnEffectType.NoEffect));

                if (s.Size != 10)
                {
                    packets.Add(s.GenerateCharSc());
                }
            }

            foreach (var s in _npcs.EnumerateValues())
            {
                if (!s.IsAlive)
                {
                    continue;
                }

                packets.Add(s.GenerateIn());

                if (s.Shop != null)
                {
                    var shopPacket = s.GenerateShop(language);
                    packets.Add(shopPacket);
                }

                if (s.Size != 10)
                {
                    packets.Add(s.GenerateCharSc());
                }
            }

            foreach (var mapItem in GetMapItemBundles())
            {
                packets.Add(mapItem.GenerateIn());
            }
            return packets;
        }

        // The client lists the placed objects next to a visitor from this table; the owner fills it from mlobjlst.
        public MltobjPacket GenerateMltobj()
        {
            return new MltobjPacket
            {
                MltobjSubPacket = MapDesignObjects.Values
                    .OrderBy(o => o.Slot)
                    .Select(o => (MltobjSubPacket?)new MltobjSubPacket
                    {
                        VNum = o.InventoryItemInstance?.ItemInstance.ItemVNum ?? 0,
                        Slot = o.Slot,
                        MapX = o.MapX,
                        MapY = o.MapY
                    })
                    .ToList()
            };
        }

        public CMapPacket GenerateCMap(bool enter)
        {
            return new CMapPacket
            {
                Type = 0,
                Id = ShownMapId ?? Map.MapId,
                IsEntering = enter
            };
        }

        // One awaited loop per map replaces the per-entity 400ms timers: entity AI
        // steps run sequentially inside the tick, so a slow tick delays the next one
        // instead of overlapping it, and a sleeping map costs one early-out per tick
        // instead of thousands of idle timers.
        public Task StartLifeAsync()
        {
            lock (_lifeLock)
            {
                if (_lifeLoop == null)
                {
                    _lifeCts = new CancellationTokenSource();
                    var token = _lifeCts.Token;
                    // Armed here rather than in the loop, so the map is ticking once this returns.
                    var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(400), Time);

                    // The loop must not inherit the work that started it, such as a handler on the
                    // entry map, or its ticks would count as that map's work.
                    using (ExecutionContext.SuppressFlow())
                    {
                        _lifeLoop = Task.Run(() => RunLifeLoopAsync(timer, token));
                    }
                }
            }

            return Task.CompletedTask;
        }

        private async Task RunLifeLoopAsync(PeriodicTimer timer, CancellationToken token)
        {
            using var _ = timer;
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    try
                    {
                        await Executor.RunAsync(TickLifeAsync);
                    }
                    catch (ObjectDisposedException) when (Executor.IsClosed)
                    {
                        return;
                    }
                    catch (Exception e)
                    {
                        NosCoreMetrics.RecordFailure(FailureBoundary.MapTick);
                        _logger.LogError(e, _logLanguage[LogLanguageKey.MAP_LIFE_TICK_FAILED], Map.MapId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        // Every step of the tick is guarded on its own, so one faulty entity or service does
        // not cost the rest of the map its buffs, regeneration or respawns for that tick.
        private async Task TickLifeAsync()
        {
            var map = new KeyValuePair<string, object?>("map.id", (int)Map.MapId);
            await RunTicksAsync(_ticks.Always);
            if (IsSleeping)
            {
                if (_reportedAwake)
                {
                    _reportedAwake = false;
                    NosCoreMetrics.MapPlayers.Record(0, map);
                    NosCoreMetrics.MapMonsters.Record(0, map);
                }

                return;
            }

            var started = Stopwatch.GetTimestamp();
            await RunTicksAsync(_ticks.Awake);
            _reportedAwake = true;
            NosCoreMetrics.MapTickDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, map);
            NosCoreMetrics.MapPlayers.Record(Sessions.Count, map);
            NosCoreMetrics.MapMonsters.Record(_monsters.Count, map);
        }

        private async Task RunTicksAsync(IReadOnlyList<IMapTick> ticks)
        {
            foreach (var tick in ticks)
            {
                try
                {
                    await tick.TickAsync(this, _clock.GetCurrentInstant());
                }
                catch (Exception e)
                {
                    NosCoreMetrics.RecordFailure(FailureBoundary.MapTick);
                    _logger.LogError(e, _logLanguage[LogLanguageKey.MAP_LIFE_STEP_FAILED], tick.GetType().Name, Map.MapId);
                }
            }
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
            Task? lifeLoop;
            lock (_lifeLock)
            {
                _lifeCts?.Cancel();
                lifeLoop = _lifeLoop;
            }

            // A tick already running walks the entities of the world below, so it has to
            // finish before the world goes - unless the tick is what is disposing the map.
            if (!Executor.IsCurrent && lifeLoop != null)
            {
                await lifeLoop;
            }

            await Executor.CloseAsync();

            lock (_lifeLock)
            {
                _lifeCts?.Dispose();
                _lifeCts = null;
                _lifeLoop = null;
            }

            EcsWorld.Dispose();
        }
    }
}
