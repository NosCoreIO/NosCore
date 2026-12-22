//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Arch.Core;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs;

public class MapWorld : IDisposable
{
    // Arch registers every world in a static table, so worlds must not be created or
    // disposed concurrently.
    private static readonly Lock WorldTableLock = new();
    private static long _lastOrder;
    private static readonly long ForwardRetention = (long)TimeSpan.FromMinutes(5).TotalMilliseconds;

    // Arch does not tolerate a structural change overlapping any other access, and a
    // component is rewritten whole on every property set. Every access to the world goes
    // through this lock; it is re-entrant and is never held across an await.
    private readonly Lock _sync = new();
    private readonly World _world;
    private readonly IClock _clock;
    private readonly long _order = Interlocked.Increment(ref _lastOrder);
    private readonly ConcurrentDictionary<Entity, (EntityLocation Location, long At)> _forwards = new();
    private readonly MapExecutor? _executor;
    private bool _disposed;

    public MapWorld(IClock clock, MapExecutor? executor = null)
    {
        _clock = clock;
        _executor = executor;
        lock (WorldTableLock)
        {
            _world = World.Create();
        }
    }

    // Runs one synchronous block against the raw world while nothing else touches it. For
    // queries and for keeping several reads and writes consistent with each other.
    public void Exclusive(Action<World> action)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            action(_world);
        }
    }

    public TResult Exclusive<TResult>(Func<World, TResult> func)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return func(_world);
        }
    }

    // Holds two worlds at once, always in the same order, for a step that has to see both
    // consistent - a player leaving one for the other.
    public static void Exclusive(MapWorld first, MapWorld second, Action action)
    {
        var (outer, inner) = first._order <= second._order ? (first, second) : (second, first);
        lock (outer._sync)
        {
            lock (inner._sync)
            {
                action();
            }
        }
    }

    // A player's entity is replaced when they change map, but a raw handle may still point at
    // the old one. The world it left remembers where it went for a while.
    public void Forward(Entity from, EntityLocation to)
    {
        var now = Environment.TickCount64;
        _forwards[from] = (to, now);
        foreach (var (entity, forward) in _forwards)
        {
            if (now - forward.At > ForwardRetention)
            {
                _forwards.TryRemove(entity, out _);
            }
        }
    }

    // The location shared by every bundle of an entity that changes world, or null for one
    // that never does.
    public EntityLocation? Locate(Entity entity)
    {
        lock (_sync)
        {
            if (!_disposed && _world.IsAlive(entity))
            {
                return _world.Has<EntityLocationComponent>(entity) ? _world.Get<EntityLocationComponent>(entity).Location : null;
            }
        }

        return _forwards.TryGetValue(entity, out var forward) ? forward.Location : null;
    }

    public bool IsAlive(Entity entity)
    {
        lock (_sync)
        {
            return !_disposed && _world.IsAlive(entity);
        }
    }

    // Reads and writes through the handle of a player who has since changed map reach the
    // entity they have now - again if they moved once more in between. The lookup happens
    // outside this world's lock, so two worlds are never locked here in an order the map
    // change could contradict.
    public T? TryGetComponent<T>(Entity entity) where T : struct
    {
        lock (_sync)
        {
            if (!_disposed && _world.IsAlive(entity))
            {
                return _world.Has<T>(entity) ? _world.Get<T>(entity) : null;
            }
        }

        EntityPlace? tried = null;
        while (MovedTo(entity, tried) is { } moved)
        {
            tried = moved;
            if (moved.World.TryGetComponentHere<T>(moved.Entity, out var component))
            {
                return component;
            }
        }

        return null;
    }

    // False only when the entity is gone; a missing component reads as null.
    private bool TryGetComponentHere<T>(Entity entity, out T? component) where T : struct
    {
        lock (_sync)
        {
            component = null;
            if (_disposed || !_world.IsAlive(entity))
            {
                return false;
            }

            if (_world.Has<T>(entity))
            {
                component = _world.Get<T>(entity);
            }

            return true;
        }
    }

    // Reads one value out of a component in place, without copying the whole component.
    public TResult Read<T, TResult>(Entity entity, ComponentReader<T, TResult> read) where T : struct
    {
        lock (_sync)
        {
            if (!_disposed && _world.IsAlive(entity) && _world.Has<T>(entity))
            {
                return read(in _world.Get<T>(entity));
            }
        }

        return ReadElsewhere(entity, read);
    }

    private TResult ReadElsewhere<T, TResult>(Entity entity, ComponentReader<T, TResult> read) where T : struct
    {
        var world = this;
        var current = entity;
        EntityPlace? tried = null;
        while (true)
        {
            lock (world._sync)
            {
                if (!world._disposed && world._world.IsAlive(current))
                {
                    return world._world.Has<T>(current)
                        ? read(in world._world.Get<T>(current))
                        : throw new InvalidOperationException($"{typeof(T).Name} missing on entity {entity}");
                }
            }

            if (MovedTo(entity, tried) is not { } moved)
            {
                throw new InvalidOperationException($"{typeof(T).Name} missing on entity {entity}");
            }

            tried = moved;
            (world, current) = (moved.World, moved.Entity);
        }
    }

    // Changes a component in place as a single step. Returns false, writing nothing, when the
    // entity is gone or lacks the component.
    public bool Write<T, TValue>(Entity entity, TValue value, ComponentWriter<T, TValue> write) where T : struct
    {
        var outcome = WriteHere(entity, value, write);
        EntityPlace? tried = null;
        while (outcome == UpdateOutcome.Gone && MovedTo(entity, tried) is { } moved)
        {
            tried = moved;
            outcome = moved.World.WriteHere(moved.Entity, value, write);
        }

        return outcome == UpdateOutcome.Done;
    }

    public bool Update<T>(Entity entity, ComponentChange<T> change) where T : struct =>
        Write<T, ComponentChange<T>>(entity, change, static (ref T component, ComponentChange<T> apply) => apply(ref component));

    private UpdateOutcome WriteHere<T, TValue>(Entity entity, TValue value, ComponentWriter<T, TValue> write) where T : struct
    {
        GuardWrite();
        lock (_sync)
        {
            if (_disposed || !_world.IsAlive(entity))
            {
                return UpdateOutcome.Gone;
            }

            if (!_world.Has<T>(entity))
            {
                return UpdateOutcome.Missing;
            }

            write(ref _world.Get<T>(entity), value);
            return UpdateOutcome.Done;
        }
    }

    public void SetComponent<T>(Entity entity, T component) where T : struct
    {
        Update<T, T>(entity, component, static (_, value) => value);
    }

    // Read-modify-write of one component as a single step, so two writers of different
    // fields of the same component do not undo each other. Returns false, writing nothing,
    // when the entity is gone or lacks the component.
    public bool Update<T, TState>(Entity entity, TState state, Func<T, TState, T> update) where T : struct
    {
        var outcome = UpdateHere(entity, state, update);
        EntityPlace? tried = null;
        while (outcome == UpdateOutcome.Gone && MovedTo(entity, tried) is { } moved)
        {
            tried = moved;
            outcome = moved.World.UpdateHere(moved.Entity, state, update);
        }

        return outcome == UpdateOutcome.Done;
    }

    private UpdateOutcome UpdateHere<T, TState>(Entity entity, TState state, Func<T, TState, T> update) where T : struct
    {
        GuardWrite();
        lock (_sync)
        {
            if (_disposed || !_world.IsAlive(entity))
            {
                return UpdateOutcome.Gone;
            }

            if (!_world.Has<T>(entity))
            {
                return UpdateOutcome.Missing;
            }

            ref var component = ref _world.Get<T>(entity);
            component = update(component, state);
            return UpdateOutcome.Done;
        }
    }

    private enum UpdateOutcome
    {
        Done,
        Missing,
        Gone,
    }

    // Where a forwarded entity is now; null once that place has been tried, which means the
    // entity is gone for good rather than moved again.
    private EntityPlace? MovedTo(Entity entity, EntityPlace? tried) =>
        _forwards.TryGetValue(entity, out var forward) && forward.Location.Current is var place && !ReferenceEquals(place, tried)
            ? place
            : null;

    public bool HasComponent<T>(Entity entity) where T : struct
    {
        lock (_sync)
        {
            return !_disposed && _world.IsAlive(entity) && _world.Has<T>(entity);
        }
    }

    public void AddComponent<T>(Entity entity, T component) where T : struct
    {
        GuardWrite();
        lock (_sync)
        {
            ThrowIfDisposed();
            _world.Add(entity, component);
        }
    }

    public Entity CreateMonster(
        int monsterId,
        NpcMonsterDto npcMonster,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction,
        short firstX,
        short firstY,
        bool isMoving,
        bool isHostile,
        bool isDisabled,
        bool respawns = true)
    {
        var now = _clock.GetCurrentInstant();
        using var scope = _sync.EnterScope();
        ThrowIfDisposed();
        var entity = _world.Create(
            new EntityIdentityComponent(monsterId, VisualType.Monster),
            new HealthComponent(npcMonster.MaxHp, npcMonster.MaxHp, true),
            new ManaComponent(npcMonster.MaxMp, npcMonster.MaxMp),
            new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
            new VisualComponent(MonsterBundleExtensions.SpawnLook(npcMonster), 0, 0, 0, false, false, false),
            new NpcDataComponent(npcMonster.NpcMonsterVNum, npcMonster.Race, npcMonster.Level, npcMonster.HeroLevel, npcMonster.Speed, 10),
            new SpawnComponent(firstX, firstY, isMoving, isHostile),
            new EffectComponent(npcMonster.EffectIdConstantly, MonsterBundleExtensions.AuraDelayMilliseconds),
            new TimingComponent(now, now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
            new NpcStateComponent(npcMonster, mapInstance, null, isDisabled),
            new NpcShopComponent(null),
            new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
            new AggroComponent(VisualType.Object, 0, 0, Instant.MinValue),
            new ChasePathComponent(null),
            new SkillCooldownComponent(new Dictionary<short, Instant>(), Instant.MinValue),
            new HitListComponent(new ConcurrentDictionary<Entity, int>()),
            new RespawnComponent(null, respawns),
            new ScriptedMonsterComponent(false, null, null, [], false),
            new ObjectiveMarkComponent(false),
            new FactionComponent(npcMonster.Faction)
        );
        return entity;
    }

    public Entity CreateNpc(
        int npcId,
        NpcMonsterDto npcMonster,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction,
        short firstX,
        short firstY,
        bool isMoving,
        bool isDisabled,
        short? dialog,
        short effect,
        short effectDelay,
        Shop? shop,
        bool respawns = true)
    {
        var now = _clock.GetCurrentInstant();
        using var scope = _sync.EnterScope();
        ThrowIfDisposed();
        var entity = _world.Create(
            new EntityIdentityComponent(npcId, VisualType.Npc),
            new HealthComponent(npcMonster.MaxHp, npcMonster.MaxHp, true),
            new ManaComponent(npcMonster.MaxMp, npcMonster.MaxMp),
            new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
            // NoAttack is strictly a "locked/untargetable" state flag here (the faction
            // rule in BattleService.CanAttack is what actually protects NPCs from
            // players — NPCs and players are allies). NPCs default to unlocked so
            // monsters can land hits on them.
            new VisualComponent(0, 0, 0, 0, false, false, false),
            new NpcDataComponent(npcMonster.NpcMonsterVNum, npcMonster.Race, npcMonster.Level, 0, npcMonster.Speed, 10),
            new SpawnComponent(firstX, firstY, isMoving, npcMonster.IsHostile),
            new EffectComponent(effect, effectDelay),
            new TimingComponent(now, now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
            new NpcStateComponent(npcMonster, mapInstance, dialog, isDisabled),
            new NpcShopComponent(shop),
            new RecipesComponent(null),
            new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
            new AggroComponent(VisualType.Object, 0, 0, Instant.MinValue),
            new ChasePathComponent(null),
            new SkillCooldownComponent(new Dictionary<short, Instant>(), Instant.MinValue),
            new HitListComponent(new ConcurrentDictionary<Entity, int>()),
            new RespawnComponent(null, respawns),
            new EscortComponent(false, 0),
            new ScriptedNpcComponent(null, false),
            new SignpostComponent(0, null, Instant.MinValue),
            new HiddenTimeSpaceStoneComponent(0, 0, null)
        );
        return entity;
    }

    public Entity CreateMate(
        int visualId,
        Services.MateService.Mate mate,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction)
    {
        var now = _clock.GetCurrentInstant();
        using var scope = _sync.EnterScope();
        ThrowIfDisposed();
        var entity = _world.Create(
            new EntityIdentityComponent(visualId, VisualType.Npc),
            new HealthComponent(mate.Hp, mate.MaxHp, true),
            new ManaComponent(mate.Mp, mate.MaxMp),
            new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
            new VisualComponent(0, 0, 0, 0, false, false, false),
            new NpcDataComponent(mate.VNum, mate.NpcMonster.Race, mate.Level, 0, mate.NpcMonster.Speed, 10),
            new SpawnComponent(positionX, positionY, false, false),
            mate.AmbientEffect(),
            new TimingComponent(now, now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
            new NpcStateComponent(mate.NpcMonster, mapInstance, null, false),
            new NpcShopComponent(null),
            new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
            new AggroComponent(VisualType.Object, 0, 0, Instant.MinValue),
            new ChasePathComponent(null),
            new SkillCooldownComponent(mate.SkillsReadyAt, Instant.MinValue),
            new SkillResetComponent(new Dictionary<long, Instant>()),
            new MateStateComponent(mate, mate.CharacterId),
            new FactionComponent(default),
            new HitListComponent(new ConcurrentDictionary<Entity, int>())
        );
        _world.Add(entity, new EntityLocationComponent(new EntityLocation(this, entity)));
        return entity;
    }

    public Entity CreateMapItem(
        long visualId,
        short vNum,
        short amount,
        Guid mapInstanceId,
        short positionX,
        short positionY,
        long? ownerId,
        Instant droppedAt,
        Guid itemInstanceId,
        IItemInstance? itemInstance,
        bool partyLoot = false)
    {
        using var scope = _sync.EnterScope();
        ThrowIfDisposed();
        var entity = _world.Create(
            new EntityIdentityComponent(visualId, VisualType.Object),
            new PositionComponent(positionX, positionY, 0, mapInstanceId),
            new MapItemDataComponent(vNum, amount, ownerId, droppedAt, itemInstanceId, itemInstance, partyLoot)
        );
        return entity;
    }

    public Entity CreatePlayer(PlayerSpawn spawn)
    {
        var now = _clock.GetCurrentInstant();
        var characterId = spawn.Character.CharacterId;
        var authority = spawn.Account.Authority;
        using var scope = _sync.EnterScope();
        ThrowIfDisposed();
        var entity = _world.Create(
            new EntityIdentityComponent((int)characterId, VisualType.Player),
            new HealthComponent(0, spawn.MaxHp, true),
            new ManaComponent(0, spawn.MaxMp),
            new PositionComponent(spawn.PositionX, spawn.PositionY, 2, spawn.MapInstanceId),
            new VisualComponent(0, 0, 0, 0, false, false, false),
            new AppearanceComponent(default, default, default, default, 0, 100),
            new ExperienceComponent(0, 0, 0, 0, 0, 0),
            new GoldComponent(0, spawn.Account.BankMoney),
            new ReputationComponent(0, 0, 0),
            new SpComponent(0, 0, 0),
            new NameComponent(spawn.Character.Name ?? string.Empty, spawn.NamePrefix),
            new CombatComponent(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
            new PlayerComponent(spawn.Account.AccountId, characterId, authority >= AuthorityType.GameMaster, spawn.Character.ServerId),
            new PlayerFlagsComponent(false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, authority, false, false, false, false),
            new TimingComponent(now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
            new SpeedComponent(spawn.Speed),
            new PlayerStateComponent(spawn.Account, spawn.Script, false, false, false, true, now, now, 0, 0, now),
            new DigestionComponent(new DigestionState()),
            PendingDelayComponent.Fresh,
            WalkAllowanceComponent.Fresh,
            NpcDialogComponent.Fresh,
            ListedTargetsComponent.Fresh,
            MinigameSessionComponent.Fresh
        );
        _world.Add(entity, new HitListComponent(new ConcurrentDictionary<Entity, int>()));
        _world.Add(entity, new BaseMapPositionComponent(0, 0, 0));
        _world.Add(entity, new SkillResetComponent(new Dictionary<long, Instant>()));
        _world.Add(entity, new FactionComponent(default));
        _world.Add(entity, WalkTrailComponent.Fresh);
        _world.Add(entity, SkillComboComponent.Fresh);
        _world.Add(entity, WarehouseWindowComponent.Fresh);
        _world.Add(entity, new ChargeComponent(null));
        _world.Add(entity, FalconComponent.Fresh);
        _world.Add(entity, new FollowUpSkillComponent(0, Instant.MinValue));
        _world.Add(entity, TeleportMarkComponent.Fresh);
        _world.Add(entity, EnergyFieldSearchComponent.Fresh);
        _world.Add(entity, new EntityLocationComponent(new EntityLocation(this, entity)));
        _world.Add(entity, default(Act4RecordComponent));
        _world.Add(entity, default(ArenaRecordComponent));
        _world.Add(entity, default(ArenaScoreComponent));
        _world.Add(entity, default(MateSlotsComponent));
        _world.Add(entity, default(CharacterRecordComponent));
        _world.Add(entity, new EffectComponent(0, PlayerBundleExtensions.WornEffectInterval));
        CharacterMapping.Load(spawn.Character, new PlayerComponentBundle(entity, this));
        return entity;
    }

    // Returns false when the entity was already gone, so callers racing to remove the same
    // entity can tell which of them did it.
    public bool DestroyEntity(Entity entity)
    {
        GuardWrite();
        lock (_sync)
        {
            if (_disposed || !_world.IsAlive(entity))
            {
                return false;
            }

            _world.Destroy(entity);
            ClearRows(keepLive: true);
            return true;
        }
    }

    // Arch moves the last row into a removed one but leaves the old copy behind the chunk's count,
    // and a disposed world keeps all its rows; either way a player who left would keep their
    // session and map reachable for as long as anything still points at this world.
    private void ClearRows(bool keepLive)
    {
        foreach (var archetype in _world.Archetypes.AsSpan())
        {
            var chunks = archetype.Chunks;
            for (var index = 0; index < chunks.Count; index++)
            {
                ref var chunk = ref chunks[index];
                var from = keepLive ? chunk.Count : 0;
                if (from == chunk.Capacity)
                {
                    continue;
                }

                foreach (var components in chunk.Components)
                {
                    Array.Clear(components, from, chunk.Capacity - from);
                }
            }
        }
    }

    // Work running on one map must reach another map's entities through that map's executor.
    // Code holding no map at all (setup, the master, a scheduled job) is not checked yet.
    [System.Diagnostics.Conditional("DEBUG")]
    private void GuardWrite()
    {
        if (_executor != null && !_executor.IsCurrent && MapExecutor.IsInsideAny)
        {
            throw new InvalidOperationException("A map's entity was written from another map's work");
        }
    }

    public void Dispose()
    {
        lock (WorldTableLock)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                ClearRows(keepLive: false);
                _world.Dispose();
            }
        }

        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
