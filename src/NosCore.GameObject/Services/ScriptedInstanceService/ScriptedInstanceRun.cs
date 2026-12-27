//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.I18N;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public partial class ScriptedInstanceRun : IInstanceRun
    {
        private static readonly Duration TickPace = Duration.FromSeconds(1);
        private static readonly Duration TimeoutReturnDelay = Duration.FromSeconds(120);

        private const short BonusEffect = 826;
        private const short BonusEffectDelay = 5000;

        private readonly IInstanceRunHost _host;
        private readonly IInstanceScript _script;
        private readonly IReadOnlyDictionary<int, MapInstance> _rooms;
        private readonly MapDoor _door = new();
        private readonly INpcMonsterCatalog _npcMonsters;
        private readonly IRandomProvider _random;
        private readonly IClock _clock;
        private readonly TimeProvider _time;
        private readonly ISessionRegistry _sessionRegistry;
        private readonly IAggroService _aggroService;
        private readonly IItemThrowService _itemThrowService;
        private readonly ILogger _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;
        private readonly IGameLanguageLocalizer _gameLanguage;
        private readonly IScriptVerbCatalog _verbs;

        private static readonly AsyncLocal<ScriptedInstanceRun?> Running = new();
        private readonly Lock _queueLock = new();
        private Task _queue = Task.CompletedTask;
        private readonly List<Func<Task>> _pending = [];
        private readonly Dictionary<int, short> _lockers = [];
        private readonly Dictionary<int, short> _lockerVNums = [];
        private readonly ConcurrentDictionary<(MapInstance Room, int MonsterId), byte> _bosses = new();
        private readonly HashSet<int> _visited = [];
        private readonly HashSet<int> _cleared = [];
        private readonly Dictionary<int, LanguageKey> _roomObjectives = [];
        private readonly Dictionary<int, RoomClock> _roomClocks = [];
        private readonly HashSet<long> _showingObjective = [];
        private readonly Dictionary<int, int> _aliveByRoom = [];
        private readonly HashSet<int> _targetLockers = [];
        internal HashSet<int> NpcFallsCounted { get; } = [];
        private readonly Dictionary<int, int> _killedByRoom = [];
        private readonly HashSet<long> _down = [];
        private readonly Dictionary<long, int> _scores = [];
        private readonly Dictionary<long, (int Room, int Dialog)> _openDialogs = [];
        private readonly HashSet<(int Room, int Dialog)> _closedDialogs = [];
        private readonly Dictionary<int, int> _roomDialogs = [];
        private readonly HashSet<int> _heldClears = [];

        // What was announced in a room while nobody was there; each list is touched on its room's executor alone.
        private readonly ConcurrentDictionary<MapInstance, List<Game18NConstString>> _heldLines = new();
        private readonly HashSet<int> _clearsAwaited = [];
        private readonly Dictionary<(ObjectiveKind Kind, short VNum), int> _objectiveProgress = [];

        private readonly ConcurrentDictionary<long, byte> _chestsOpened = new();
        private readonly ConcurrentDictionary<(Guid Room, long MonsterId), MonsterDamage> _damage = new();
        private MonsterDamage? _dying;
        private bool _isHandlingFall;
        private readonly Dictionary<int, long> _newestArrival = [];
        private readonly List<(MapInstance Room, int NpcId)> _escorts = [];
        private readonly ConcurrentDictionary<(Guid Room, long NpcId), byte> _livingNpcs = new();
        private readonly List<(Duration At, Action<IInstanceRun> Step)> _scheduled = [];
        private readonly List<(Duration Delay, Action<IInstanceRun> Step)> _afterWin = [];
        private readonly List<(Instant At, Func<Task> Work)> _delayed = [];
        private readonly Queue<Func<Task>> _answers = new();
        private readonly Dictionary<(int Room, short VNum), Spot> _lastFalls = [];
        private Instant? _scriptStartedAt;
        private int _chain;
        private long? _opener;
        private bool _hasExit;
        private bool _killedAll;
        private bool _protectedNpcFell;
        private int? _starters;
        private Instant? _clockEndsAt;
        private Instant? _clockPausedAt;

        // A clock broadcast already queued in this trigger reaches a player who has just arrived.
        private bool _clockBroadcastQueued;
        private Instant _endedAt;
        private Instant? _returnAt;
        private Instant? _wakesAt;
        private readonly TimeSpan _stepTimeout;
        private readonly RunLife _life;

        public ScriptedInstanceRun(IInstanceRunHost host, IInstanceScript script,
            IReadOnlyDictionary<int, MapInstance> rooms, INpcMonsterCatalog npcMonsters,
            IRandomProvider random, IClock clock, TimeProvider time, ISessionRegistry sessionRegistry, IAggroService aggroService,
            IItemThrowService itemThrowService, ILogger logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameLanguageLocalizer gameLanguage, TimeSpan stepTimeout, IScriptVerbCatalog verbs)
        {
            _stepTimeout = stepTimeout;
            _verbs = verbs;
            _host = host;
            _life = new RunLife(host.AsksToStart && script.Definition.Rooms.Count > 0);
            _script = script;
            _rooms = rooms;
            foreach (var room in rooms.Values)
            {
                room.Door = _door;
            }

            _npcMonsters = npcMonsters;
            _random = random;
            _clock = clock;
            _time = time;
            _sessionRegistry = sessionRegistry;
            _aggroService = aggroService;
            _itemThrowService = itemThrowService;
            _logger = logger;
            _logLanguage = logLanguage;
            _gameLanguage = gameLanguage;
            Rooms = rooms.ToDictionary(s => s.Key, s => s.Value.MapInstanceId);
            StartedAt = clock.GetCurrentInstant();
        }

        public IInstanceRunHost Host => _host;

        public string Name => _host.Name;

        public IReadOnlyDictionary<int, Guid> Rooms { get; }

        // True for exactly one caller: the one that gets to tear the rooms down.
        public bool TryCloseIfEmpty() => _door.TryClose(() => _rooms.Values.All(room => room.Sessions.Count == 0));

        // Keeps the rooms for somebody about to come in; null once they are being torn down.
        public IDisposable? TryHoldOpen() => _door.TryHold();

        public Instant StartedAt { get; }

        // Since when no player has stood in any of the run's rooms, as last seen by the service's tick.
        internal Instant? EmptySince { get; set; }

        public EndStateType? EndState { get; private set; }

        // Why the script gave the run up; null when it only failed.
        public Game18NConstString? FailReason { get; private set; }

        internal bool IsOver => _life.IsOver;

        private bool HasBegun => _scriptStartedAt != null;

        // Started and, where the host asks first, confirmed: what giving up the run is measured against.
        public bool IsUnderWay => _life.State == RunState.UnderWay;

        internal bool AwaitsStart => _life.AwaitsStart;

        // Others may join the run only until its start is confirmed.
        public bool AcceptsJoiners => _life.AwaitsStart;

        private int? FirstRoom => _script.Definition.Rooms is [var first, ..] ? first.Key : null;

        public int MonstersSummoned { get; private set; }

        public int MonstersKilled { get; internal set; }

        public int NpcsSummoned { get; internal set; }

        public int NpcsLost { get; private set; }

        // Each player's own score, shown to them as it changes. Each kill scores for its killer, a kill that
        // continues a run of marked monsters scores more the longer the run, and each cleared room adds a set
        // amount to every player in it.
        public int ScoreOf(long characterId) => _scores.GetValueOrDefault(characterId);

        public int RoomsVisited => _visited.Count;

        // The players' hits on the monster whose death won the run, for a host that ranks them.
        public MonsterDamage? WinningKillDamage { get; private set; }

        // The moment the win was earned, which a held-back win shows a little later.
        public Instant? WonAt { get; private set; }

        // The first boss the run spawned, which names the raid in its announcements.
        public short? BossVNum { get; private set; }

        // When a player first stood in a room with a living boss.
        public Instant? BossFacedAt { get; private set; }

        // The whole percent of the clock that was left when the run ended, 0 for a run without a clock.
        public int PercentOfClockLeft { get; private set; }

        public TimeSpan Elapsed => _scriptStartedAt is { } startedAt
            ? (_clock.GetCurrentInstant() - startedAt).ToTimeSpan()
            : TimeSpan.Zero;

        public Task StartAsync() => RunAsync(BeginAsync);

        // Whoever got in plays, also when somebody else's entry failed.
        public Task EnterAndStartAsync(IReadOnlyCollection<ClientSession> players,
            Func<ClientSession, PlayerComponentBundle, Task> enter) =>
            StartWithAsync(players, async (session, player) =>
            {
                await enter(session, player);
                return true;
            }, null);

        // The same for players who signed up on the open world: whoever fell, went elsewhere or could not be moved by
        // their turn is turned away, still in that turn and without a player once they left, and only the others arrive.
        public Task TakeInAndStartAsync(Func<ClientSession, bool> mayEnter, IReadOnlyCollection<ClientSession> players,
            Func<ClientSession, PlayerComponentBundle, Task> enter, Func<ClientSession, PlayerComponentBundle, Task>? arrived = null,
            Func<ClientSession, PlayerComponentBundle?, Task>? turnedAway = null) =>
            StartWithAsync(players, async (session, player) =>
            {
                using var turn = await session.PacketLock.AcquireAsync();
                var canJoin = mayEnter(session);
                var isInside = false;
                try
                {
                    if (canJoin)
                    {
                        await enter(session, player);
                    }
                }
                finally
                {
                    isInside = canJoin && session.PlayerIs(p => p.MapInstance is { } room && RoomOf(room.MapInstanceId) != null);
                    if (!isInside && turnedAway != null)
                    {
                        await turnedAway(session, session.TryGetCharacter(out var current) ? current : null);
                    }
                }

                return isInside;
            }, arrived);

        private async Task StartWithAsync(IReadOnlyCollection<ClientSession> players,
            Func<ClientSession, PlayerComponentBundle, Task<bool>> enter, Func<ClientSession, PlayerComponentBundle, Task>? arrived)
        {
            var inside = new List<ClientSession>();
            var entering = players.ForEachPlayerAsync(async (session, player) =>
            {
                if (await enter(session, player))
                {
                    inside.Add(session);
                }
            });
            await Task.WhenAny(entering);
            var arriving = arrived == null ? Task.CompletedTask : inside.ForEachPlayerAsync(arrived);
            await Task.WhenAny(arriving);
            await StartAsync();
            await Task.WhenAll(entering, arriving);
        }

        private Task BeginAsync()
        {
            if (!_life.TryFire(RunTrigger.Begin))
            {
                return Task.CompletedTask;
            }

            _scriptStartedAt = _clock.GetCurrentInstant().Minus(Duration.FromTimeSpan(_host.AlreadyElapsed));
            return CallScriptAsync(run => _script.OnFirstEnter(run));
        }

        // A kill nobody is credited with adds nothing to the score and ends a run of marked monsters. A kill after
        // the run has ended adds nothing either. The points go to the player credited with the kill alone, so a
        // party member's kills never move another player's running score.
        public Task MonsterKilledAsync(Guid mapInstanceId, short vNum, bool isBonus = false,
            Action<IInstanceRun>? deathStep = null, byte? killerLevel = null, long? monsterId = null, long? scorer = null,
            bool isTarget = false, Spot? fellAt = null)
        {
            return RunAsync(async () =>
            {
                MonsterDamage? damage = null;
                if (monsterId is { } id)
                {
                    _damage.TryRemove((mapInstanceId, id), out damage);
                }

                var room = RoomOf(mapInstanceId);
                if (room == null)
                {
                    return;
                }

                MonstersKilled++;
                if (fellAt is { } cell)
                {
                    _lastFalls[(room.Value, vNum)] = cell;
                }

                _killedByRoom[room.Value] = _killedByRoom.GetValueOrDefault(room.Value) + 1;
                if (_cleared.Contains(room.Value))
                {
                    // In a room cleared some other way than by its last fall, the monsters left keep it open until they fall.
                    _pending.Add(() => IsUncleared(room.Value) ? Task.CompletedTask : ShowRoomAsync(room.Value, isUncleared: false));
                }

                Advance(ObjectiveKind.KillMonster, vNum);
                _chain = isBonus && killerLevel != null ? _chain + 1 : 0;
                if (!IsOver && !IsLoserMode && killerLevel is { } level && scorer is { } scorerId
                    && _npcMonsters.GetNpcMonster(vNum) is { } killed)
                {
                    AddToScore(scorerId, _host.KillPoints(killed.Level, level, _chain));
                }

                var aliveBefore = _aliveByRoom.GetValueOrDefault(room.Value);
                _aliveByRoom[room.Value] = Math.Max(0, aliveBefore - 1);
                if (_life.State == RunState.Abandoned)
                {
                    return;
                }

                // Kept until the room's clear is handled too, so a success the clear asks for still ranks this kill.
                _dying = damage;
                _isHandlingFall = true;
                try
                {
                    await CallScriptAsync(run => _script.OnMonsterKilled(run, room.Value, vNum));
                    if (deathStep != null)
                    {
                        await CallScriptAsync(deathStep);
                    }

                    if (isBonus)
                    {
                        MarkOneMonster(room.Value);
                    }

                    if (!_lockers.TryGetValue(room.Value, out var remaining))
                    {
                        if (aliveBefore > 0 && _aliveByRoom[room.Value] == 0 && !IsOver)
                        {
                            await ClearAfterLastFallAsync(room.Value, () => _aliveByRoom[room.Value] == 0);
                        }

                        return;
                    }

                    if (remaining <= 0 || (_lockerVNums.TryGetValue(room.Value, out var counted) && counted != vNum)
                        || (_targetLockers.Contains(room.Value) && !isTarget))
                    {
                        return;
                    }

                    _lockers[room.Value] = --remaining;
                    var lockerRoom = room.Value;
                    _pending.Add(() => _host.LockerChangedAsync(this, lockerRoom));
                    _pending.Add(() => _host.GoalCountedAsync(this, lockerRoom));
                    if (remaining == 0)
                    {
                        await ClearAfterLastFallAsync(room.Value, () => true);
                    }
                }
                finally
                {
                    _isHandlingFall = false;
                    _dying = null;
                }
            });
        }

        // Monsters called by a monster of the room are part of it: it clears once they have fallen too.
        public Task MonstersCalledAsync(Guid mapInstanceId, int count) => RunAsync(() =>
        {
            if (RoomOf(mapInstanceId) is { } room)
            {
                _aliveByRoom[room] = _aliveByRoom.GetValueOrDefault(room) + count;
            }

            return Task.CompletedTask;
        });

        // A player's own hit on a monster of the run, whose damage is kept only for a host that ranks it. The hit queue
        // reports it as the blow is applied, before the death it may cause, and never lands a blow on a dead monster.
        public void MonsterDamaged(Guid mapInstanceId, long monsterId, int maxHp, long characterId, int damage)
        {
            if (damage <= 0)
            {
                return;
            }

            _host.PlayerHitMonster(characterId, damage);
            if (!_host.RanksDamage)
            {
                return;
            }

            _damage.GetOrAdd((mapInstanceId, monsterId), _ => new MonsterDamage(maxHp)).Add(characterId, damage);
        }

        // Only a monster summoned with hit or HP steps is reported, so a script that asked for none is never called.
        // The hit was survived, so its steps run even if a later hit has killed the monster since.
        public Task MonsterHitAsync(Guid mapInstanceId, Action<IInstanceRun>? hitStep,
            IReadOnlyList<Action<IInstanceRun>> crossedThresholds)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) == null || IsOver)
                {
                    return;
                }

                if (hitStep != null)
                {
                    await CallScriptAsync(hitStep);
                }

                foreach (var step in crossedThresholds)
                {
                    await CallScriptAsync(step);
                }
            });
        }

        // Monsters that arrive while the clear is held back keep the room open: it clears once they have fallen too.
        // A clock that runs out meanwhile has already paid the room.
        private Task ClearAfterLastFallAsync(int room, Func<bool> isStillClear)
        {
            var isOnClock = _roomClocks.ContainsKey(room);
            if (_host.ClearDelay == TimeSpan.Zero)
            {
                return RoomClearedAsync(room, isOnClock);
            }

            if (_clearsAwaited.Add(room))
            {
                AfterClearDelay(async () =>
                {
                    _clearsAwaited.Remove(room);
                    if (isStillClear())
                    {
                        await RoomClearedAsync(room, isOnClock);
                    }
                });
            }

            return Task.CompletedTask;
        }

        // The kill stays the winning one while its consequences are held back.
        private void AfterClearDelay(Func<Task> work)
        {
            var lastFall = _dying;
            Later(Duration.FromTimeSpan(_host.ClearDelay), async () =>
            {
                _dying = lastFall;
                try
                {
                    await work();
                }
                finally
                {
                    _dying = null;
                }
            });
        }

        private async Task RoomClearedAsync(int room, bool isOnClock)
        {
            // Official runs leave a room uncleared while its talk is open, even with every monster down.
            if (_roomDialogs.ContainsKey(room))
            {
                _heldClears.Add(room);
                return;
            }

            // A room on its own clock is not over when one wave dies: its objective stays up, and it scores when the clock stops.
            if (!isOnClock && _roomObjectives.Remove(room))
            {
                QueueForEach(room, HideObjectiveAsync);
            }

            // Added before the script hears of the clear, so a clear that ends the run is shown before its score.
            if (!isOnClock)
            {
                ScoreRoom(room);
            }

            var beforeScript = _pending.Count;
            _clearBringsMonsters = false;
            _clearing = room;
            try
            {
                await CallScriptAsync(run => _script.OnRoomCleared(run, room));
            }
            finally
            {
                _clearing = null;
            }

            _cleared.Add(room);

            // Shown before anything the clear brings, the score included, unless it brings the room's next wave.
            if (!_clearBringsMonsters && beforeScript <= _pending.Count)
            {
                _pending.Insert(beforeScript, () => ShowRoomAsync(room, isUncleared: false));
            }
        }

        // The counters are taken as they stand now, so a step that ends the run on this advance still
        // shows the last one before the ending.
        private void Advance(ObjectiveKind kind, short vNum, int amount = 1)
        {
            var objective = _script.Definition.Objectives.FirstOrDefault(o => o.Counts(kind, vNum));
            vNum = objective?.VNum ?? vNum;
            _objectiveProgress[(kind, vNum)] = _objectiveProgress.GetValueOrDefault((kind, vNum)) + amount;
            if (objective != null
                && !IsOver && GenerateMissionInfo() is { } missionInfo)
            {
                _pending.Add(() => BroadcastAsync(missionInfo));
            }
        }

        // Every player in the room scores it, whoever made the last kill.
        internal void ScoreRoom(int room)
        {
            if (IsOver)
            {
                return;
            }

            foreach (var player in PlayersOf(_rooms[room]).ToList())
            {
                AddToScore(player.CharacterId, _host.RoomClearedPoints);
            }
        }

        // Packet traces show one marked monster, picked at random, in any room with monsters unless its clock runs.
        internal void MarkOneMonster(int room)
        {
            if (!_host.ShowsScore || _roomClocks.ContainsKey(room))
            {
                return;
            }

            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var alive = mapInstance.EnumerateMonsters().Where(m => m.IsAlive && !m.IsSummoned()).ToList();
                if (alive.Count > 0 && !alive.Any(m => m.IsBonus))
                {
                    var marked = alive[_random.Next(0, alive.Count)];
                    marked.IsBonus = true;
                    marked.Effect = BonusEffect;
                    marked.EffectDelay = BonusEffectDelay;
                }

                return Task.CompletedTask;
            }));
        }

        internal void TakeTheMarkOff(int room) => OnRoomLater(_rooms[room], async () =>
        {
            foreach (var monster in _rooms[room].EnumerateMonsters().Where(m => m.IsBonus).ToList())
            {
                var unmarked = monster;
                unmarked.IsBonus = false;
                unmarked.Effect = 0;
                await _rooms[room].SendPacketAsync(unmarked.GenerateEff(0));
            }
        });

        // Each player's running score is shown to that player alone.
        private void AddToScore(long characterId, int points)
        {
            if (!_host.ShowsScore)
            {
                return;
            }

            var total = _scores[characterId] = ScoreOf(characterId) + points;
            var score = new RnscPacket { Score = total };
            _pending.Add(() => _sessionRegistry.GetSessionByCharacterId(characterId) is { } session
                ? session.SendPacketAsync(score)
                : Task.CompletedTask);
        }

        private RnscPacket GenerateScore(long characterId) => new() { Score = ScoreOf(characterId) };

        // A player who falls loses their running score. The whole room sees the reset, while each survivor's
        // next point carries on from their own score.
        // For a host's hooks only, like StoodUp.
        public Task ResetScoreAsync(PlayerComponentBundle player)
        {
            if (!_host.ShowsScore || player.MapInstance is not { } room)
            {
                return Task.CompletedTask;
            }

            _scores.Remove(player.CharacterId);
            return room.SendPacketAsync(new RnscPacket { Score = 0 });
        }

        public Task ItemCollectedAsync(Guid mapInstanceId, short vNum, short amount)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) is not { } room || IsOver)
                {
                    return;
                }

                Advance(ObjectiveKind.CollectItem, vNum, amount);
                await CallScriptAsync(run => _script.OnItemCollected(run, room, vNum));
            });
        }

        public Task RunStepAsync(Guid mapInstanceId, Action<IInstanceRun> step)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) == null || IsOver)
                {
                    return;
                }

                await CallScriptAsync(step);
            });
        }

        public Task ExitReachedAsync(Guid mapInstanceId)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) is not { } room || IsOver)
                {
                    return;
                }

                if (_script.Definition.Objectives.Any(o => _objectiveProgress.GetValueOrDefault((o.Kind, o.VNum)) < o.Count)
                    || (_script.Definition.KillsAllMonsters && !_killedAll))
                {
                    var exitRoom = _rooms[room];
                    _pending.Add(() => OnRoom(exitRoom, () => exitRoom.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.HaveIncompleteMission))));
                    return;
                }

                await CallScriptAsync(run => _script.OnExitReached(run, room));
            });
        }

        // Lets a host change its own state from outside the run's triggers, such as from a packet.
        public Task RunHostAsync(Func<Task> work)
        {
            return RunAsync(() =>
            {
                if (!IsOver)
                {
                    _pending.Add(work);
                }

                return Task.CompletedTask;
            });
        }

        // The script starts once the first player has finished entering, so what it summons
        // reaches a client that is already on the map.
        public Task EnteredAsync(ClientSession session, Guid mapInstanceId)
        {
            return RunAsync(async () =>
            {
                var room = RoomOf(mapInstanceId);
                if (session.PlayerIs(IsVisitedBy))
                {
                    ShowClock(session);
                    return;
                }

                var discovered = room != null && _visited.Add(room.Value);
                (int Room, RoomClock Clock)? ticking = room is { } clocked && _roomClocks.TryGetValue(clocked, out var roomClock)
                    ? (clocked, roomClock)
                    : null;
                if (room != null && session.HasPlayerEntity)
                {
                    _opener ??= session.Character.CharacterId;
                    _newestArrival[room.Value] = session.Character.CharacterId;
                    BringEscorts(session.Character, room.Value);
                }

                // The room map and score come before anything the script says, and the map window and
                // mission window before what the room itself says on entry.
                var arriving = room != null && session.HasPlayerEntity && !IsOver;
                var firstSight = false;
                if (arriving && room is { } arrivedIn)
                {
                    firstSight = DrawRoomMap(session, arrivedIn);
                    if (_host.ShowsScore)
                    {
                        var score = GenerateScore(session.Character.CharacterId);
                        _pending.Add(() => session.SendPacketAsync(score));
                    }
                }

                if (_host.StartsOnFirstEntry)
                {
                    await BeginAsync();
                }

                if (arriving && !IsOver)
                {
                    if (firstSight)
                    {
                        var window = GenerateRoomMapWindow(RsfmPacketType.Open);
                        _pending.Add(() => session.SendPacketAsync(window));
                    }

                    if (GenerateMissionInfo() is { } missionInfo)
                    {
                        _pending.Add(() => session.SendPacketAsync(missionInfo));
                    }
                }

                if (discovered && room is { } entered && HasBegun && !IsOver)
                {
                    await CallScriptAsync(run => _script.OnRoomEntered(run, entered));
                }

                // A room's objective set while discovering it reaches this player through Objective.
                if (room is { } current && session.HasPlayerEntity && !IsOver)
                {
                    if (_roomObjectives.TryGetValue(current, out var objective))
                    {
                        if (!discovered)
                        {
                            _pending.Add(() => StartMissionAsync(session, s => ShowObjectiveAsync(s, objective)));
                        }
                    }
                    else if (_showingObjective.Contains(session.Character.CharacterId))
                    {
                        _pending.Add(() => HideObjectiveAsync(session));
                    }

                    // A talk nobody has closed yet is shown again, so a room waiting on it is not stuck.
                    if (_roomDialogs.TryGetValue(current, out var dialog))
                    {
                        var player = session.Character;
                        PauseClock();
                        _pending.Add(() => _openDialogs.GetValueOrDefault(player.CharacterId) == (current, dialog)
                            ? Task.CompletedTask
                            : ShowDialogAsync(player, current, dialog));
                    }
                }

                if (ticking is { } shown && !IsOver && _roomClocks.GetValueOrDefault(shown.Room) == shown.Clock)
                {
                    var roomClockPacket = GenerateRoomClock(shown.Clock);
                    _pending.Add(() => session.SendPacketAsync(roomClockPacket));
                }

                ShowClock(session);

                if (arriving && room is { } reached)
                {
                    var reachedRoom = _rooms[reached];
                    _pending.Add(() => OnRoom(reachedRoom, () => AnnounceHeldLinesAsync(reachedRoom)));
                    _pending.Add(() => OnRoom(reachedRoom, () => session.SendPacketsAsync(BossBars(reachedRoom))));
                    _pending.Add(() => _host.ArrivedAsync(this, session, reached));
                }
            });
        }

        private void ShowClock(ClientSession session)
        {
            if (_clockEndsAt == null || IsOver || _clockBroadcastQueued)
            {
                return;
            }

            var clockPacket = GenerateClock();
            // The talk an arrival opens is registered by an earlier queued step, so the hold is decided when sending.
            _pending.Add(async () =>
            {
                await session.SendPacketAsync(clockPacket);
                if (HeldForTalk)
                {
                    await session.SendPacketAsync(Hold);
                }
            });
        }

        public Task PlayerDownAsync(PlayerComponentBundle player)
        {
            return RunAsync(() =>
            {
                // The mission window is not sent again; the fallen player is told how many revivals are left.
                if (player.MapInstance is { } map && RoomOf(map.MapInstanceId) != null && !IsOver && _down.Add(player.CharacterId))
                {
                    _pending.Add(() => _host.PlayerDownAsync(this, player));
                }

                return Task.CompletedTask;
            });
        }

        public Task RevivalAnsweredAsync(PlayerComponentBundle player, RevivalType answer)
        {
            return RunAsync(() =>
            {
                if (!IsOver && _down.Contains(player.CharacterId))
                {
                    _pending.Add(() => _host.RevivalAnsweredAsync(this, player, answer));
                }

                return Task.CompletedTask;
            });
        }

        // A player gone from the run holds nothing in it any more: they may come back to it, and the others play on.
        // Not awaited, since the run may itself be waiting for the packets of the player who leaves.
        public void PlayerLeft(long characterId) => QueueUnawaited(() =>
        {
            _down.Remove(characterId);
            _showingObjective.Remove(characterId);
            _standingIn.Remove(characterId);
            _shownRoomMap.Remove(characterId);
            if (_openDialogs.Remove(characterId) && _openDialogs.Count == 0)
            {
                ResumeClock();
            }

            FreeEscortsOf(characterId);
            if (!IsOver)
            {
                _pending.Add(() => _host.PlayerLeftAsync(this, characterId));
            }

            return Task.CompletedTask;
        });

        public bool IsDown(long characterId) => _down.Contains(characterId);

        // For a host that brings a fallen player back; only call it from one of the host's hooks.
        public void StoodUp(long characterId) => _down.Remove(characterId);

        public Task TickAsync()
        {
            return RunAsync(async () =>
            {
                var now = _clock.GetCurrentInstant();
                await GiveAnswersAsync();
                if (!IsOver && HasBegun)
                {
                    _pending.Add(() => _host.TickAsync(this));
                    if (_escorts.Count > 0)
                    {
                        _pending.Add(RecruitEscortsAsync);
                    }
                }

                if (HasBegun)
                {
                    _pending.Add(() => _host.HudTickAsync(this));
                }

                if (!_bosses.IsEmpty)
                {
                    if (BossFacedAt == null && !IsOver && _bosses.Keys.Any(boss =>
                        PlayersOf(boss.Room).Any()))
                    {
                        BossFacedAt = now;
                    }

                    _pending.Add(ShowBossBarsAsync);
                }

                if (!AwaitsStart && _clockPausedAt is { } pausedAt && now - pausedAt >= TalkPauseLimit)
                {
                    ResumeClock();
                }

                if (!IsOver && HeldForTalk)
                {
                    FreezeClock();
                }

                if (!IsOver && _clockEndsAt is { } endsAt && _clockPausedAt == null && now >= endsAt)
                {
                    _clockEndsAt = null;
                    await CallScriptAsync(run => _script.OnTimeout(run));
                    if (!IsOver)
                    {
                        End(EndStateType.Timeout);
                    }
                }

                await PlayDueStepsAsync(now);

                if (_returnAt is { } returnAt && now >= returnAt)
                {
                    _returnAt = null;
                    _pending.Add(() => ReturnEveryoneAsync(_host.ReturnAsync));
                }
            });
        }

        private async Task PlayDueStepsAsync(Instant now)
        {
            while (!IsOver && NextDueStep(now) is { } step)
            {
                await CallScriptAsync(step);
            }

            while (!IsOver && _delayed.FindIndex(d => d.At <= now) is var due and >= 0)
            {
                var work = _delayed[due].Work;
                _delayed.RemoveAt(due);
                await work();
            }

            while (EndState == EndStateType.Success && _afterWin.FindIndex(s => _endedAt.Plus(s.Delay) <= now) is var next and >= 0)
            {
                var step = _afterWin[next].Step;
                _afterWin.RemoveAt(next);
                await CallScriptAsync(step);
            }
        }

        private Instant? NextStepAt()
        {
            var next = _afterWin.Select(step => _endedAt.Plus(step.Delay)).Where(_ => EndState == EndStateType.Success);
            if (!IsOver)
            {
                next = next.Concat(_delayed.Select(step => step.At));
                if (_scriptStartedAt is { } startedAt)
                {
                    next = next.Concat(_scheduled.Take(1).Select(step => startedAt.Plus(step.At)));
                }
            }

            return next.Select(at => (Instant?)at).Min();
        }

        // The tick looks at the run once a second; a step due sooner is played at its own moment, or a landing marked
        // 1.65 seconds ahead would come after one second or after two.
        private void WakeForNextStep()
        {
            var now = _clock.GetCurrentInstant();
            if (NextStepAt() is not { } next || next - now >= TickPace || _wakesAt <= next)
            {
                return;
            }

            _wakesAt = next;
            using (ExecutionContext.SuppressFlow())
            {
                _ = WakeAsync(next, next - now);
            }
        }

        private async Task WakeAsync(Instant at, Duration wait)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Max(1, Math.Ceiling(wait.TotalMilliseconds))), _time);
            await RunAsync(() =>
            {
                if (_wakesAt == at)
                {
                    _wakesAt = null;
                }

                return PlayDueStepsAsync(_clock.GetCurrentInstant());
            });
        }

        private Action<IInstanceRun>? NextDueStep(Instant now)
        {
            if (_scriptStartedAt is not { } startedAt)
            {
                return null;
            }

            var index = _scheduled.FindIndex(s => startedAt.Plus(s.At) <= now);
            if (index < 0)
            {
                return null;
            }

            var step = _scheduled[index].Step;
            _scheduled.RemoveAt(index);
            return step;
        }

        // Work the engine or its host holds back for a while, timed from now rather than from the script's start.
        // It is checked on each tick, and dropped once the run is over.
        internal void Later(Duration delay, Func<Task> work) => _delayed.Add((_clock.GetCurrentInstant().Plus(delay), work));

        private Task AnswerAsync(Func<Task> work)
        {
            if (!_host.AnswersOnTheTick)
            {
                return work();
            }

            _answers.Enqueue(work);
            return Task.CompletedTask;
        }

        private async Task GiveAnswersAsync()
        {
            while (!IsOver && _answers.TryDequeue(out var answer))
            {
                await answer();
            }
        }

        // For a host's hooks: packets sent once the delay is over, if the run is still going.
        public void SendLater(TimeSpan delay, Func<Task> send) => Later(Duration.FromTimeSpan(delay), () =>
        {
            _pending.Add(send);
            return Task.CompletedTask;
        });

        public void At(TimeSpan elapsed, Action<IInstanceRun> step)
        {
            var at = Duration.FromTimeSpan(elapsed);
            var index = _scheduled.FindIndex(s => s.At > at);
            _scheduled.Insert(index < 0 ? _scheduled.Count : index, (at, step));
        }

        public void AfterWin(TimeSpan delay, Action<IInstanceRun> step) => _afterWin.Add((Duration.FromTimeSpan(delay), step));

        public bool CallFighters(int room) => Ask<CallFightersQuery, bool>(new CallFightersQuery(room));

        public void OpenBout(int room) => Do(new OpenBoutVerb(room));

        public int FightersStanding(int room) => Ask<FightersStandingQuery, int>(new FightersStandingQuery(room));

        public void EndBout(int room) => Do(new EndBoutVerb(room));

        public void CompleteKillAll()
        {
            if (!_script.Definition.KillsAllMonsters || _killedAll || IsOver)
            {
                return;
            }

            _killedAll = true;
            if (GenerateMissionInfo() is { } missionInfo)
            {
                _pending.Add(() => BroadcastAsync(missionInfo));
            }
        }

        // A run whose protected NPC has fallen is lost, even while its failure waits to be shown.
        // A win on a monster's fall is held back like a room's clear.
        public void Succeed()
        {
            if (_protectedNpcFell || IsOver || WonAt != null)
            {
                return;
            }

            WonAt = _clock.GetCurrentInstant();
            WinningKillDamage = _dying;

            if (!_isHandlingFall || _host.ClearDelay == TimeSpan.Zero)
            {
                End(EndStateType.Success);
                return;
            }

            AfterClearDelay(() =>
            {
                End(EndStateType.Success);
                return Task.CompletedTask;
            });
        }

        // Each player opens the reward chest of a successful run once.
        public bool TryOpenChest(long characterId) =>
            EndState == EndStateType.Success && _chestsOpened.TryAdd(characterId, 0);

        public void Fail() => End(EndStateType.Fail);

        public void Fail(Game18NConstString reason)
        {
            FailReason ??= reason;
            Fail();
        }

        // For a host's hooks only, like StoodUp.
        public void MemberGaveUp() => End(EndStateType.PartyMemberFailed);

        // For a host's hooks only, like StoodUp.
        public void RunOutOfLives() => End(EndStateType.LivesExhausted);

        public Task RunOutOfLivesAsync() => RunAsync(() =>
        {
            RunOutOfLives();
            return Task.CompletedTask;
        });

        // Neither the clock nor a last life lost takes away a win that is only held back.
        private void End(EndStateType state)
        {
            if (_life.TryFire(RunTrigger.End))
            {
                Settle(WonAt == null ? state : EndStateType.Success);
            }
        }

        private void Settle(EndStateType state)
        {
            EndState = state;
            PercentOfClockLeft = PercentOfClockLeftNow();
            _clockEndsAt = null;
            _clockPausedAt = null;
            _scheduled.Clear();
            _delayed.Clear();
            _answers.Clear();
            _endedAt = _clock.GetCurrentInstant();
            _returnAt = _endedAt.Plus(state switch
            {
                EndStateType.Timeout => TimeoutReturnDelay,
                EndStateType.LivesExhausted => Duration.FromTimeSpan(_host.OutOfLivesReturnDelay),
                _ => Duration.FromTimeSpan(_host.ReturnDelay)
            });
            foreach (var room in _rooms.Values)
            {
                room.IsPvp = false;
                room.MonstersStandStill = _host.FreezesMonstersAtTheEnd;
            }

            _pending.Add(() =>
            {
                _life.TryFire(RunTrigger.ShowEnding);
                return _host.EndedAsync(this, state);
            });
        }

        internal int? RoomOf(Guid mapInstanceId)
        {
            foreach (var (key, room) in _rooms)
            {
                if (room.MapInstanceId == mapInstanceId)
                {
                    return key;
                }
            }

            return null;
        }

        // Who plays the run: what it counts, asks, rewards and charges for.
        public IEnumerable<ClientSession> Players() => Everyone().Where(session => !session.PlayerIs(IsVisitedBy));

        // The players and whoever only came to look, for what empties the rooms.
        private IEnumerable<ClientSession> Everyone() =>
            _rooms.Values.SelectMany(room => _sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId));

        public bool IsVisitedBy(PlayerComponentBundle player) => player.VisitedRun == this;

        public async Task BroadcastAsync(IPacket packet)
        {
            foreach (var room in _rooms.Values)
            {
                await room.SendPacketAsync(packet);
            }
        }

        // The host stands its own players up before it sends them back; nobody else does it for a visitor.
        public Task ReturnEveryoneAsync(Func<ClientSession, Task> sendBack) => Everyone().ForEachPlayerAsync(async (session, player) =>
        {
            if (IsVisitedBy(player) && !player.IsAlive)
            {
                await player.ReviveInPlaceAsync(percent: 0);
            }

            await sendBack(session);
        });

        // A script that throws or never returns is abandoned: a stuck script cannot be stopped,
        // so its verbs are shut off, the run fails, and everyone is sent back as after any
        // other ending.
        private void Abandon()
        {
            var endingShown = _life.State == RunState.Ended;
            if (_life.TryFire(RunTrigger.Abandon) && !endingShown)
            {
                // An ending that was asked for but never reached the players is replaced by the failure.
                Settle(EndStateType.Fail);
            }
        }

        private async Task CallScriptAsync(Action<IInstanceRun> call)
        {
            var scope = new InstanceRunScope(this);
            try
            {
                await Task.Run(() => call(scope)).WaitAsync(_stepTimeout);
            }
            catch (TimeoutException)
            {
                scope.Close();
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_SCRIPT_TIMED_OUT], Name, _stepTimeout);
                NosCoreMetrics.RecordFailure(FailureBoundary.Script);
                throw new ScriptAbandonedException();
            }
            catch (Exception exception)
            {
                scope.Close();
                _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_SCRIPT_FAILED], Name);
                NosCoreMetrics.RecordFailure(FailureBoundary.Script);
                throw new ScriptAbandonedException();
            }
        }

        private void Do<TVerb>(TVerb verb) => _verbs.Verb<TVerb>().Handle(this, verb);

        private TResult Ask<TQuery, TResult>(TQuery query) => _verbs.Query<TQuery, TResult>().Handle(this, query);

        internal MapInstance Room(int room) => _rooms[room];

        internal IRandomProvider Random => _random;

        // Runs once the current trigger returns, on the room's own executor.
        internal void OnRoomLater(MapInstance room, Func<Task> action) => _pending.Add(() => OnRoom(room, action));

        // Work left on a room's queue by an abandoned run must not land after the failure.
        private async Task OnRoom(MapInstance room, Func<Task> action)
        {
            try
            {
                await room.Executor.RunAsync(() => _life.State == RunState.Abandoned ? Task.CompletedTask : action());
            }
            catch (ObjectDisposedException) when (room.Executor.IsClosed)
            {
                // Everyone has left the run and its room is gone.
            }
        }

        // Triggers and the work they ask for run one at a time, in the order they were raised. The work
        // is carried out once the script has returned, so a script never sees the run half-applied.
        // onItsOwn takes the trigger's place when nothing waits for it, for a trigger whose caller acts on its result.
        private Task RunAsync(Func<Task> trigger, Func<Task>? onItsOwn = null)
        {
            if (Running.Value != this)
            {
                if (!MapExecutor.IsInsideAny)
                {
                    return EnqueueFromPacketAsync(trigger, onItsOwn);
                }

                // A packet handler gives its map back while it waits for its trigger's turn.
                if (MapExecutor.CanStepAway)
                {
                    return MapExecutor.StepAwayAsync(() => EnqueueFromPacketAsync(trigger, onItsOwn));
                }
            }

            // Work on a map's executor, or one of this run's own triggers, may be what a trigger ahead in
            // the queue is waiting for, so it queues the trigger without waiting for it or lending it its hold.
            RequestInProgress.Settle();
            QueueUnawaited(onItsOwn ?? trigger);
            return Task.CompletedTask;
        }

        private void QueueUnawaited(Func<Task> trigger)
        {
            if (!ExecutionContext.IsFlowSuppressed())
            {
                using (ExecutionContext.SuppressFlow())
                {
                    Enqueue(trigger);
                }
            }
            else
            {
                Enqueue(trigger);
            }
        }

        // A trigger ahead in the queue may be moving the player whose packet waits here, which takes that player's
        // packet lock. The packet then goes on without waiting, and its trigger runs in its turn.
        private async Task EnqueueFromPacketAsync(Func<Task> trigger, Func<Task>? onItsOwn)
        {
            if (SessionPacketLock.WantedByOthers() is not { } wanted)
            {
                await Enqueue(trigger);
                return;
            }

            var waitedFor = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var ran = Enqueue(trigger, waitedFor, onItsOwn);
            await Task.WhenAny(waitedFor.Task, wanted);
            if (!waitedFor.TrySetResult(false))
            {
                await ran;
                return;
            }

            RequestInProgress.Settle();
        }

        private Task Enqueue(Func<Task> trigger, TaskCompletionSource<bool>? waitedFor = null, Func<Task>? onItsOwn = null)
        {
            lock (_queueLock)
            {
                _queue = _queue.ContinueWith(_ => waitedFor == null || waitedFor.TrySetResult(true)
                        ? RunTriggerAsync(trigger)
                        : RunOnItsOwnAsync(onItsOwn ?? trigger), CancellationToken.None,
                    TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
                return _queue;
            }
        }

        // The packet that raised the trigger no longer waits for it, so it lends it neither its map nor its session.
        private Task RunOnItsOwnAsync(Func<Task> trigger)
        {
            using (ExecutionContext.SuppressFlow())
            {
                return Task.Run(() => RunTriggerAsync(trigger));
            }
        }

        private async Task RunTriggerAsync(Func<Task> trigger)
        {
            Running.Value = this;
            _clockBroadcastQueued = false;
            try
            {
                await trigger();
            }
            catch (ScriptAbandonedException)
            {
                _pending.Clear();
                Abandon();
            }
            catch (Exception exception)
            {
                _pending.Clear();
                _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_FAILED], Name);
                NosCoreMetrics.RecordFailure(FailureBoundary.ScriptedInstance);
                return;
            }

            await ApplyPendingAsync();
            WakeForNextStep();
        }

        private async Task ApplyPendingAsync()
        {
            while (_pending.Count > 0)
            {
                var step = _pending[0];
                _pending.RemoveAt(0);
                try
                {
                    await step().WaitAsync(_stepTimeout);
                }
                catch (TimeoutException)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_STEP_TIMED_OUT], Name, _stepTimeout);
                    NosCoreMetrics.RecordFailure(FailureBoundary.ScriptedInstance);
                    _pending.Clear();
                    Abandon();
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, _logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_STEP_FAILED], Name);
                    NosCoreMetrics.RecordFailure(FailureBoundary.ScriptedInstance);
                }
            }
        }

        private sealed class ScriptAbandonedException : Exception;
    }
}
