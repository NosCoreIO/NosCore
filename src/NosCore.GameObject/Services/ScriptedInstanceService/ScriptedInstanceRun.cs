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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class ScriptedInstanceRun : IInstanceRun
    {
        private static readonly Duration TimeoutReturnDelay = Duration.FromSeconds(120);
        private static readonly Duration ProtectedNpcFailDelay = Duration.FromMilliseconds(1500);
        private const int EscortReach = 4;
        private const int EscortJoinedEffect = 5004;
        private const byte EscortJoinedAction = 3;

        private const short BonusEffect = 826;
        private const short BonusEffectDelay = 5000;

        private readonly IInstanceRunHost _host;
        private readonly IInstanceScript _script;
        private readonly IReadOnlyDictionary<int, MapInstance> _rooms;
        private readonly INpcMonsterCatalog _npcMonsters;
        private readonly IRandomProvider _random;
        private readonly IClock _clock;
        private readonly ISessionRegistry _sessionRegistry;
        private readonly IAggroService _aggroService;
        private readonly IItemThrowService _itemThrowService;
        private readonly ILogger _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;
        private readonly IGameLanguageLocalizer _gameLanguage;

        private static readonly AsyncLocal<ScriptedInstanceRun?> Running = new();
        private readonly Lock _queueLock = new();
        private Task _queue = Task.CompletedTask;
        private readonly List<Func<Task>> _pending = [];
        private readonly Dictionary<int, short> _lockers = [];
        private readonly Dictionary<int, short> _lockerVNums = [];
        private readonly Dictionary<int, short> _lockerGoals = [];
        private readonly ConcurrentDictionary<(MapInstance Room, int MonsterId), byte> _bosses = new();
        private readonly HashSet<int> _visited = [];
        private readonly HashSet<int> _cleared = [];
        private readonly Dictionary<int, LanguageKey> _roomObjectives = [];
        private readonly Dictionary<int, RoomClock> _roomClocks = [];
        private readonly Dictionary<int, int> _roomClockStarts = [];
        private readonly HashSet<long> _showingObjective = [];
        private readonly HashSet<long> _shownRoomMap = [];
        private readonly Dictionary<int, int> _aliveByRoom = [];
        private readonly HashSet<int> _targetLockers = [];
        private readonly Dictionary<int, int> _killedByRoom = [];
        private readonly HashSet<long> _down = [];
        private readonly Dictionary<long, int> _scores = [];
        private readonly Dictionary<long, (int Room, int Dialog)> _openDialogs = [];
        private readonly HashSet<(int Room, int Dialog)> _closedDialogs = [];
        private readonly Dictionary<int, int> _roomDialogs = [];
        private readonly HashSet<int> _heldClears = [];
        private readonly ConcurrentDictionary<int, byte> _markAwaited = new();
        private readonly Dictionary<(ObjectiveKind Kind, short VNum), int> _objectiveProgress = [];

        private readonly ConcurrentDictionary<long, byte> _chestsOpened = new();
        private readonly ConcurrentDictionary<(Guid Room, long MonsterId), MonsterDamage> _damage = new();
        private MonsterDamage? _dying;
        private readonly Dictionary<int, long> _newestArrival = [];
        private readonly List<(MapInstance Room, int NpcId)> _escorts = [];
        private readonly ConcurrentDictionary<(Guid Room, long NpcId), byte> _livingNpcs = new();
        private readonly List<(Duration At, Action<IInstanceRun> Step)> _scheduled = [];
        private readonly List<(Instant At, Action Work)> _delayed = [];
        private Instant? _scriptStartedAt;
        private int _nextPortalId;
        private int _chain;
        private bool _started;
        private bool _startConfirmed;
        private long? _opener;
        private bool _hasExit;
        private bool _killedAll;
        private bool _protectedNpcFell;
        private Instant? _clockEndsAt;
        private Instant? _clockPausedAt;

        // A clock broadcast already queued in this trigger reaches a player who has just arrived.
        private bool _clockBroadcastQueued;
        private Duration _clockLimit;
        private Instant? _returnAt;
        private readonly TimeSpan _stepTimeout;
        private volatile bool _abandoned;
        private bool _endingApplied;

        public ScriptedInstanceRun(IInstanceRunHost host, IInstanceScript script,
            IReadOnlyDictionary<int, MapInstance> rooms, INpcMonsterCatalog npcMonsters,
            IRandomProvider random, IClock clock, ISessionRegistry sessionRegistry, IAggroService aggroService,
            IItemThrowService itemThrowService, ILogger logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameLanguageLocalizer gameLanguage, TimeSpan stepTimeout)
        {
            _stepTimeout = stepTimeout;
            _host = host;
            _script = script;
            _rooms = rooms;
            _npcMonsters = npcMonsters;
            _random = random;
            _clock = clock;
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

        private int _closed;

        // True for exactly one caller: the one that gets to tear the rooms down.
        public bool TryClose() => Interlocked.Exchange(ref _closed, 1) == 0;

        public Instant StartedAt { get; }

        public EndStateType? EndState { get; private set; }

        public bool HasStarted => _started;

        private bool AwaitsStart => _host.AsksToStart && !_startConfirmed && FirstRoom != null;

        private int? FirstRoom => _script.Definition.Rooms is [var first, ..] ? first.Key : null;

        public int MonstersSummoned { get; private set; }

        public int MonstersKilled { get; private set; }

        public int NpcsSummoned { get; private set; }

        public int NpcsLost { get; private set; }

        // Each player's own score, shown to them as it changes. Each kill scores for its killer, a kill that
        // continues a run of marked monsters scores more the longer the run, and each cleared room adds a set
        // amount to every player in it.
        public int ScoreOf(long characterId) => _scores.GetValueOrDefault(characterId);

        public int RoomsVisited => _visited.Count;

        // The players' hits on the monster whose death won the run, for a host that ranks them.
        public MonsterDamage? WinningKillDamage { get; private set; }

        // The first boss the run spawned, which names the raid in its announcements.
        public short? BossVNum { get; private set; }

        // When a player first stood in a room with a living boss.
        public Instant? BossFacedAt { get; private set; }

        // The whole percent of the clock that was left when the run ended, 0 for a run without a clock.
        public int PercentOfClockLeft { get; private set; }

        public TimeSpan Elapsed => _scriptStartedAt is { } startedAt
            ? (_clock.GetCurrentInstant() - startedAt).ToTimeSpan()
            : TimeSpan.Zero;

        public Task StartAsync()
        {
            return RunAsync(async () =>
            {
                if (_started || _abandoned)
                {
                    return;
                }

                await BeginAsync();
            });
        }

        private Task BeginAsync()
        {
            _started = true;
            _scriptStartedAt = _clock.GetCurrentInstant().Minus(Duration.FromTimeSpan(_host.AlreadyElapsed));
            return CallScriptAsync(run => _script.OnFirstEnter(run));
        }

        // A kill nobody is credited with adds nothing to the score and ends a run of marked monsters. A kill after
        // the run has ended adds nothing either. The points go to the player credited with the kill alone, so a
        // party member's kills never move another player's running score.
        public Task MonsterKilledAsync(Guid mapInstanceId, short vNum, bool isBonus = false,
            Action<IInstanceRun>? deathStep = null, byte? killerLevel = null, long? monsterId = null, long? scorer = null,
            bool isTarget = false)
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
                _killedByRoom[room.Value] = _killedByRoom.GetValueOrDefault(room.Value) + 1;
                Advance(ObjectiveKind.KillMonster, vNum);
                _chain = isBonus && killerLevel != null ? _chain + 1 : 0;
                if (EndState == null && killerLevel is { } level && scorer is { } scorerId
                    && _npcMonsters.GetNpcMonster(vNum) is { } killed)
                {
                    AddToScore(scorerId, _host.KillPoints(killed.Level, level, _chain));
                }

                var aliveBefore = _aliveByRoom.GetValueOrDefault(room.Value);
                _aliveByRoom[room.Value] = Math.Max(0, aliveBefore - 1);
                if (_abandoned)
                {
                    return;
                }

                // Kept until the room's clear is handled too, so a success the clear asks for still ranks this kill.
                _dying = damage;
                try
                {
                    await CallScriptAsync(run => _script.OnMonsterKilled(run, room.Value, vNum));
                    if (deathStep != null)
                    {
                        await CallScriptAsync(deathStep);
                    }

                    if (isBonus)
                    {
                        PassTheMark(room.Value);
                    }

                    if (!_lockers.TryGetValue(room.Value, out var remaining))
                    {
                        if (aliveBefore > 0 && _aliveByRoom[room.Value] == 0 && EndState == null)
                        {
                            await RoomClearedAsync(room.Value);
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
                        await RoomClearedAsync(room.Value);
                    }
                }
                finally
                {
                    _dying = null;
                }
            });
        }

        // A player's own hit on a monster of the run, whose damage is kept only for a host that ranks it. The hit queue
        // reports it as the blow is applied, before the death it may cause, and never lands a blow on a dead monster.
        public void MonsterDamaged(Guid mapInstanceId, long monsterId, int maxHp, long characterId, int damage)
        {
            if (damage <= 0)
            {
                return;
            }

            _host.PlayerHitMonster(characterId);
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
                if (RoomOf(mapInstanceId) == null || EndState != null || _abandoned)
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

        private async Task RoomClearedAsync(int room)
        {
            // Official runs leave a room uncleared while its talk is open, even with every monster down.
            if (_roomDialogs.ContainsKey(room))
            {
                _heldClears.Add(room);
                return;
            }

            // A room on its own clock is not over when one wave dies, so its objective stays up.
            if (!_roomClocks.ContainsKey(room) && _roomObjectives.Remove(room))
            {
                foreach (var session in SessionsIn(room))
                {
                    _pending.Add(() => HideObjectiveAsync(session));
                }
            }

            // Added before the script hears of the clear, so a clear that ends the run is shown before its score.
            // Every player in the room scores it, whoever made the last kill.
            if (EndState == null)
            {
                foreach (var player in PlayersOf(_rooms[room]).ToList())
                {
                    AddToScore(player.CharacterId, _host.RoomClearedPoints);
                }
            }

            await CallScriptAsync(run => _script.OnRoomCleared(run, room));
            _cleared.Add(room);
        }

        // The counters are taken as they stand now, so a step that ends the run on this advance still
        // shows the last one before the ending.
        private void Advance(ObjectiveKind kind, short vNum, int amount = 1)
        {
            var objective = _script.Definition.Objectives.FirstOrDefault(o => o.Counts(kind, vNum));
            vNum = objective?.VNum ?? vNum;
            _objectiveProgress[(kind, vNum)] = _objectiveProgress.GetValueOrDefault((kind, vNum)) + amount;
            if (objective != null
                && EndState == null && GenerateMissionInfo() is { } missionInfo)
            {
                _pending.Add(() => BroadcastAsync(missionInfo));
            }
        }

        // Packet traces move the mark to a living monster of the same room, picked at random, or to the next
        // one summoned there when none is left.
        private void PassTheMark(int room)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var alive = mapInstance.EnumerateMonsters().Where(m => m.IsAlive && !m.IsSummoned()).ToList();
                if (alive.Any(m => m.IsBonus))
                {
                    return Task.CompletedTask;
                }

                if (alive.Count == 0)
                {
                    _markAwaited.TryAdd(room, 0);
                }
                else
                {
                    Mark(alive[_random.Next(0, alive.Count)]);
                }

                return Task.CompletedTask;
            }));
        }

        private static void Mark(MonsterComponentBundle monster)
        {
            monster.IsBonus = true;
            monster.Effect = BonusEffect;
            monster.EffectDelay = BonusEffectDelay;
        }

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

        public Task MonsterCastAsync(Guid mapInstanceId, short vNum, short skill)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) is not { } room || EndState != null || _abandoned)
                {
                    return;
                }

                await CallScriptAsync(run => _script.OnMonsterCast(run, room, vNum, skill));
            });
        }

        public Task ItemCollectedAsync(Guid mapInstanceId, short vNum, short amount)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) is not { } room || EndState != null || _abandoned)
                {
                    return;
                }

                Advance(ObjectiveKind.CollectItem, vNum, amount);
                await CallScriptAsync(run => _script.OnItemCollected(run, room, vNum));
            });
        }

        public Task NpcFellAsync(Guid mapInstanceId, Action<IInstanceRun> deathStep)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) == null || EndState != null || _abandoned)
                {
                    return;
                }

                await CallScriptAsync(deathStep);
            });
        }

        public Task ExitReachedAsync(Guid mapInstanceId)
        {
            return RunAsync(async () =>
            {
                if (RoomOf(mapInstanceId) is not { } room || EndState != null || _abandoned)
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
                if (EndState == null)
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
                var discovered = room != null && _visited.Add(room.Value);
                if (room != null && session.HasPlayerEntity)
                {
                    _opener ??= session.Character.CharacterId;
                    _newestArrival[room.Value] = session.Character.CharacterId;
                    BringEscorts(session.Character, room.Value);
                }

                // The room map and score come before anything the script says, and the map window and
                // mission window before what the room itself says on entry.
                var arriving = room != null && session.HasPlayerEntity && EndState == null;
                var firstSight = false;
                if (arriving && room is { } arrivedIn)
                {
                    firstSight = DrawRoomMap(session, arrivedIn, discovered);
                    if (_host.ShowsScore)
                    {
                        var score = GenerateScore(session.Character.CharacterId);
                        _pending.Add(() => session.SendPacketAsync(score));
                    }
                }

                if (!_started && !_abandoned && _host.StartsOnFirstEntry)
                {
                    await BeginAsync();
                }

                if (arriving && EndState == null)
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

                if (discovered && room is { } entered && _started && !_abandoned && EndState == null)
                {
                    await CallScriptAsync(run => _script.OnRoomEntered(run, entered));
                }

                // A room's objective set while discovering it reaches this player through Objective.
                if (room is { } current && session.HasPlayerEntity && EndState == null)
                {
                    if (_roomObjectives.TryGetValue(current, out var objective))
                    {
                        if (!discovered)
                        {
                            _pending.Add(() => ShowObjectiveAsync(session, objective));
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

                if (_clockEndsAt != null && EndState == null && !_clockBroadcastQueued)
                {
                    var clockPacket = GenerateClock();
                    // The talk this arrival opens is registered by an earlier queued step, so the hold is decided when sending.
                    _pending.Add(async () =>
                    {
                        await session.SendPacketAsync(clockPacket);
                        if (HeldForTalk)
                        {
                            await session.SendPacketAsync(Hold);
                        }
                    });
                }

                if (arriving && room is { } reached)
                {
                    var reachedRoom = _rooms[reached];
                    _pending.Add(() => OnRoom(reachedRoom, () => session.SendPacketsAsync(BossBars(reachedRoom))));
                    _pending.Add(() => _host.ArrivedAsync(this, session, reached));
                }
            });
        }

        public Task PlayerDownAsync(PlayerComponentBundle player)
        {
            return RunAsync(() =>
            {
                // The mission window is not sent again; the fallen player is told how many revivals are left.
                if (player.MapInstance is { } map && RoomOf(map.MapInstanceId) != null && EndState == null && _down.Add(player.CharacterId))
                {
                    _pending.Add(() => _host.PlayerDownAsync(this, player));
                }

                return Task.CompletedTask;
            });
        }

        public Task RevivalAnsweredAsync(PlayerComponentBundle player)
        {
            return RunAsync(() =>
            {
                if (EndState == null && _down.Contains(player.CharacterId))
                {
                    _pending.Add(() => _host.RevivalAnsweredAsync(this, player));
                }

                return Task.CompletedTask;
            });
        }

        public bool IsDown(long characterId) => _down.Contains(characterId);

        // For a host that brings a fallen player back; only call it from one of the host's hooks.
        public void StoodUp(long characterId) => _down.Remove(characterId);

        public Task TickAsync()
        {
            return RunAsync(async () =>
            {
                var now = _clock.GetCurrentInstant();
                if (EndState == null && _started)
                {
                    _pending.Add(() => _host.TickAsync(this));
                    if (_escorts.Count > 0)
                    {
                        _pending.Add(RecruitEscortsAsync);
                    }
                }

                if (_started)
                {
                    _pending.Add(() => _host.HudTickAsync(this));
                }

                if (!_bosses.IsEmpty)
                {
                    if (BossFacedAt == null && EndState == null && _bosses.Keys.Any(boss =>
                        _sessionRegistry.GetClientSessionsByMapInstance(boss.Room.MapInstanceId).Any()))
                    {
                        BossFacedAt = now;
                    }

                    _pending.Add(ShowBossBarsAsync);
                }

                if (!AwaitsStart && _clockPausedAt is { } pausedAt && now - pausedAt >= TalkPauseLimit)
                {
                    ResumeClock();
                }

                if (EndState == null && HeldForTalk)
                {
                    FreezeClock();
                }

                if (EndState == null && _clockEndsAt is { } endsAt && _clockPausedAt == null && now >= endsAt)
                {
                    _clockEndsAt = null;
                    await CallScriptAsync(run => _script.OnTimeout(run));
                    if (EndState == null)
                    {
                        End(EndStateType.Timeout);
                    }
                }

                while (EndState == null && !_abandoned && NextDueStep(now) is { } step)
                {
                    await CallScriptAsync(step);
                }

                while (EndState == null && !_abandoned && _delayed.FindIndex(d => d.At <= now) is var due and >= 0)
                {
                    var work = _delayed[due].Work;
                    _delayed.RemoveAt(due);
                    work();
                }

                if (_returnAt is { } returnAt && now >= returnAt)
                {
                    _returnAt = null;
                    _pending.Add(ReturnEveryoneAsync);
                }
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
        private void Later(Duration delay, Action work) => _delayed.Add((_clock.GetCurrentInstant().Plus(delay), work));

        // For a host's hooks: packets sent once the delay is over, if the run is still going.
        public void SendLater(TimeSpan delay, Func<Task> send) => Later(Duration.FromTimeSpan(delay), () => _pending.Add(send));

        public void At(TimeSpan elapsed, Action<IInstanceRun> step)
        {
            var at = Duration.FromTimeSpan(elapsed);
            var index = _scheduled.FindIndex(s => s.At > at);
            _scheduled.Insert(index < 0 ? _scheduled.Count : index, (at, step));
        }

        public void SummonWave(int room, byte wave)
        {
            var mapInstance = _rooms[room];
            foreach (var line in _host.WaveMonsters(wave))
            {
                if (_npcMonsters.GetNpcMonster(line.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, line.VNum);
                    continue;
                }

                for (var i = 0; i < line.Amount; i++)
                {
                    var (x, y) = mapInstance.Map.RandomWalkableCell(_random, 100) ?? (0, 0);
                    Counted(room);
                    _pending.Add(() => OnRoom(mapInstance, () =>
                    {
                        var monster = mapInstance.SpawnMonster(npcMonster, x, y, line.IsMoving);
                        return mapInstance.SendPacketAsync(monster.GenerateIn());
                    }));
                }
            }
        }

        public void DropWave(int room, byte wave)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _host.DropWaveAsync(mapInstance, wave)));
        }

        public void Throw(int room, Spot around, int spread, params ItemPile[] piles)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _itemThrowService.ThrowAsync(mapInstance, around, spread, piles)));
        }

        public int MonstersAlive(int room) => _aliveByRoom.GetValueOrDefault(room);

        public bool WasCleared(int room) => _cleared.Contains(room);

        public int PlayersIn(int room) => PlayersOf(_rooms[room]).Count();

        public int KillsIn(int room) => _killedByRoom.GetValueOrDefault(room);

        public bool OneSideStanding(int room)
        {
            var standing = PlayersOf(_rooms[room]).Where(p => !_down.Contains(p.CharacterId)).ToList();
            return standing.All(p => standing.All(o => o.CharacterId == p.CharacterId
                || p.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, o.VisualId))));
        }

        public void SetPvp(int room, bool isPvp)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.IsPvp = isPvp;
                return Task.CompletedTask;
            }));
        }

        private IEnumerable<PlayerComponentBundle> PlayersOf(MapInstance room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId)
                .Where(s => s.HasPlayerEntity)
                .Select(s => s.Character);

        private void Counted(int room)
        {
            MonstersSummoned++;
            _aliveByRoom[room] = _aliveByRoom.GetValueOrDefault(room) + 1;
        }

        public void Summon(int room, params MonsterSpawn[] monsters)
        {
            var mapInstance = _rooms[room];
            foreach (var spawn in monsters)
            {
                if (_npcMonsters.GetNpcMonster(spawn.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, spawn.VNum);
                    continue;
                }

                Counted(room);
                _pending.Add(() => OnRoom(mapInstance, () =>
                {
                    var monster = mapInstance.SummonMonster(npcMonster, spawn.At.X, spawn.At.Y, spawn.IsHostile);
                    monster.DeathStep = spawn.OnDeath;
                    monster.IsTarget = spawn.IsTarget;
                    monster.NeverStrikes = npcMonster.BasicHitChance == 0;
                    if (spawn.Dialog != 0)
                    {
                        monster.Dialog = spawn.Dialog;
                    }

                    if (spawn.OnHit != null || spawn.OnHpBelow is { Count: > 0 })
                    {
                        monster.HitStep = spawn.OnHit;
                        monster.HpThresholds = spawn.OnHpBelow ?? [];
                    }

                    if (spawn.Hatches is { } hatching)
                    {
                        Hatch(mapInstance, monster, hatching, spawn.IsHostile);
                    }

                    var markAwaited = _markAwaited.TryRemove(room, out _);
                    if (spawn.IsBonus || markAwaited)
                    {
                        Mark(monster);
                    }

                    List<IPacket> appearing = [monster.GenerateIn()];
                    if (spawn.IsBoss)
                    {
                        _bosses.TryAdd((mapInstance, (int)monster.VisualId), 0);
                        BossVNum ??= spawn.VNum;
                        appearing.Add(monster.GenerateRboss());
                    }

                    if (spawn.Says is { } line)
                    {
                        appearing.Add(monster.GenerateSayi(SayColorType.Default, line));
                    }

                    return mapInstance.SendPacketsAsync(appearing);
                }));
            }
        }

        private void Hatch(MapInstance mapInstance, MonsterComponentBundle monster, Hatching hatching, bool isHostile)
        {
            if (_npcMonsters.GetNpcMonster(hatching.Into) is not { } into)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, hatching.Into);
                return;
            }

            Later(Duration.FromTimeSpan(hatching.After), () => _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                if (!monster.IsAlive)
                {
                    return;
                }

                monster.IsAlive = false;
                _aggroService.Clear(monster);
                await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                MonstersSummoned++;
                var hatched = mapInstance.SummonMonster(into, monster.PositionX, monster.PositionY, isHostile);
                hatched.IsTarget = monster.IsTarget;
                await mapInstance.SendPacketAsync(hatched.GenerateIn());
            })));
        }

        public void SummonNpcs(int room, params NpcSpawn[] npcs)
        {
            var mapInstance = _rooms[room];
            foreach (var spawn in npcs)
            {
                if (_npcMonsters.GetNpcMonster(spawn.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, spawn.VNum);
                    continue;
                }

                NpcsSummoned++;
                _pending.Add(() => OnRoom(mapInstance, () =>
                {
                    var npc = mapInstance.SummonNpc(npcMonster, spawn.At.X, spawn.At.Y);
                    npc.IsHostile |= spawn.IsAlly;
                    npc.DeathStep = spawn.OnDeath;
                    npc.IsProtected = spawn.IsProtected;
                    if (spawn.IsEscort)
                    {
                        npc.IsEscort = true;
                        _escorts.Add((mapInstance, (int)npc.VisualId));
                    }
                    else
                    {
                        _livingNpcs.TryAdd((mapInstance.MapInstanceId, npc.VisualId), 0);
                    }

                    return spawn.Says is { } line
                        ? mapInstance.SendPacketsAsync([npc.GenerateIn(), npc.GenerateSayi(SayColorType.Default, line)])
                        : mapInstance.SendPacketAsync(npc.GenerateIn());
                }));
            }
        }

        private async Task RecruitEscortsAsync()
        {
            foreach (var (room, npcId) in _escorts)
            {
                if (room.GetNpcById(npcId) is not { IsAlive: true, LeaderId: 0 } escort)
                {
                    continue;
                }

                if (PlayersOf(room)
                        .Where(p => p.IsAlive && Math.Max(Math.Abs(p.PositionX - escort.PositionX),
                            Math.Abs(p.PositionY - escort.PositionY)) <= EscortReach)
                        .Select(p => (PlayerComponentBundle?)p)
                        .FirstOrDefault() is not { } leader)
                {
                    continue;
                }

                escort.LeaderId = leader.CharacterId;
                await room.SendPacketAsync(escort.GenerateEff(EscortJoinedEffect));
                await leader.SendPacketAsync(new CtlPacket
                {
                    Type = VisualType.Npc, PetId = escort.VisualId, Action = EscortJoinedAction, Unknown = 0
                });
                await room.SendPacketAsync(escort.GenerateCond());
            }
        }

        // A led escort is carried over beside its leader rather than walking, as the rooms are separate maps.
        private void BringEscorts(PlayerComponentBundle leader, int room)
        {
            var arrival = _rooms[room];
            for (var i = 0; i < _escorts.Count; i++)
            {
                var index = i;
                var (left, npcId) = _escorts[index];
                if (left == arrival)
                {
                    continue;
                }

                _pending.Add(() => OnRoom(left, async () =>
                {
                    if (left.GetNpcById(npcId) is not { IsAlive: true } npc || npc.LeaderId != leader.CharacterId)
                    {
                        return;
                    }

                    var (hp, mp, npcMonster, isHostile) = (npc.Hp, npc.Mp, npc.NpcMonster, npc.IsHostile);
                    left.RemoveNpc(npc);
                    await left.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = npcId });
                    _pending.Add(() => OnRoom(arrival, () =>
                    {
                        var moved = arrival.SummonNpc(npcMonster, leader.PositionX, leader.PositionY);
                        moved.Hp = hp;
                        moved.Mp = mp;
                        moved.IsHostile = isHostile;
                        moved.IsEscort = true;
                        moved.LeaderId = leader.CharacterId;
                        _escorts[index] = (arrival, (int)moved.VisualId);
                        return arrival.SendPacketAsync(moved.GenerateIn());
                    }));
                }));
            }
        }

        // An escort or a protected NPC has fallen. The run fails about two seconds later: checked on the
        // one-second tick, a 1.5 s wait fails it between 1.5 and 2.5 s after the fall. Whether the failed-mission
        // line comes first is the script's choice.
        public Task ProtectedNpcFellAsync(Guid mapInstanceId)
        {
            return RunAsync(() =>
            {
                if (RoomOf(mapInstanceId) != null && EndState == null && !_abandoned && !_protectedNpcFell)
                {
                    _protectedNpcFell = true;
                    Later(ProtectedNpcFailDelay, () =>
                    {
                        if (_script.Definition.AnnouncesProtectedNpcFall)
                        {
                            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.QuickMissionFailed)));
                        }

                        End(EndStateType.Fail);
                    });
                }

                return Task.CompletedTask;
            });
        }

        public Task NpcFellAsync(Guid mapInstanceId, long npcId)
        {
            return RunAsync(() =>
            {
                if (_livingNpcs.TryRemove((mapInstanceId, npcId), out _))
                {
                    NpcsLost++;
                }

                return Task.CompletedTask;
            });
        }

        public void Hunt(int room, short vNum)
        {
            if (_npcMonsters.GetNpcMonster(vNum) is not { } npcMonster)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, vNum);
                return;
            }

            MonstersSummoned++;
            var mapInstance = _rooms[room];
            var preyId = _newestArrival.TryGetValue(room, out var characterId) ? characterId : (long?)null;
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var prey = PlayersOf(mapInstance).FirstOrDefault(p => p.CharacterId == preyId && p.IsAlive);
                var (x, y) = prey is { } target
                    ? (target.PositionX, target.PositionY)
                    : mapInstance.Map.RandomWalkableCell(_random, 100) ?? ((short)0, (short)0);
                var monster = mapInstance.SpawnMonster(npcMonster, x, y, true);
                if (prey is { } hunted)
                {
                    _aggroService.AddThreat(monster, hunted, 1);
                }

                return mapInstance.SendPacketAsync(monster.GenerateIn());
            }));
        }

        public void Dismiss(int room, short vNum)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList())
                {
                    monster.IsAlive = false;
                    _aggroService.Clear(monster);
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                }
            }));
        }

        public void Dismiss(int room)
        {
            var mapInstance = _rooms[room];
            _aliveByRoom[room] = 0;
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.IsAlive).ToList())
                {
                    monster.IsAlive = false;
                    _aggroService.Clear(monster);
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                }
            }));
        }

        public void SetRates(int room, int experience, int drops)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.XpRate = experience;
                mapInstance.DropRate = drops;
                return Task.CompletedTask;
            }));
        }

        public void SpawnPortal(int fromRoom, Spot at, int toRoom, Spot arrival, bool locked = true)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = from.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = from.MapInstanceId,
                DestinationMapId = to.Map.MapId,
                DestinationX = arrival.X,
                DestinationY = arrival.Y,
                DestinationMapInstanceId = to.MapInstanceId,
                Type = locked ? PortalType.Closed : PortalType.Open
            };
            _pending.Add(() => OnRoom(from, () =>
            {
                from.Portals.Add(portal);
                return from.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public void SpawnTeamPortal(int room, Spot at, Spot arrival)
        {
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = mapInstance.Map.MapId,
                DestinationX = arrival.X,
                DestinationY = arrival.Y,
                DestinationMapInstanceId = mapInstance.MapInstanceId,
                Type = PortalType.Raid
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        // Runs on the room's own executor, from the packet of the player who stepped on the portal.
        public async Task<bool> CarryRoomAsync(PlayerComponentBundle player)
        {
            var room = player.MapInstance;
            if (RoomOf(room.MapInstanceId) == null || EndState != null
                || room.Portals.FirstOrDefault(s => s.Type == PortalType.Raid
                    && s.DestinationMapInstanceId == room.MapInstanceId
                    && Math.Max(Math.Abs(s.SourceX - player.PositionX), Math.Abs(s.SourceY - player.PositionY)) <= 2) is not { } portal)
            {
                return false;
            }

            foreach (var carried in PlayersOf(room).ToList())
            {
                await carried.TeleportAsync(portal.DestinationX, portal.DestinationY);
                foreach (var mate in carried.Mates.Values.Where(m => m.IsTeamMember))
                {
                    if (mate.Entity is { } entity && entity.MapInstance == room)
                    {
                        await entity.TeleportAsync(portal.DestinationX, portal.DestinationY);
                    }
                }
            }

            return true;
        }

        public void UnlockPortal(int fromRoom, int toRoom)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom].MapInstanceId;
            _pending.Add(() => OnRoom(from, async () =>
            {
                foreach (var portal in from.Portals.Where(s => s.DestinationMapInstanceId == to && s.Type != PortalType.Open).ToList())
                {
                    await from.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.Open;
                    await from.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        public void LockPortal(int fromRoom, int toRoom)
        {
            var from = _rooms[fromRoom];
            var to = _rooms[toRoom].MapInstanceId;
            _pending.Add(() => OnRoom(from, async () =>
            {
                foreach (var portal in from.Portals.Where(s => s.DestinationMapInstanceId == to && s.Type == PortalType.Open).ToList())
                {
                    await from.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.Closed;
                    await from.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        public bool IsPortalOpen(int fromRoom, int toRoom)
        {
            var to = _rooms[toRoom].MapInstanceId;
            return _rooms[fromRoom].Portals.Any(s => s.DestinationMapInstanceId == to && s.Type == PortalType.Open);
        }

        public void SpawnExit(int room, Spot at, bool locked = true)
        {
            _hasExit = true;
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = mapInstance.Map.MapId,
                Type = locked ? PortalType.TsEndClosed : PortalType.TsEnd
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public void UnlockExit(int room)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var portal in mapInstance.Portals.Where(s => s.Type == PortalType.TsEndClosed).ToList())
                {
                    await mapInstance.SendPacketAsync(portal.GenerateRemovalGp());
                    portal.Type = PortalType.TsEnd;
                    await mapInstance.SendPacketAsync(portal.GenerateGp());
                }
            }));
        }

        // The way home is drawn as a plain portal to map 4998, which is no map of the client.
        public const short WayOutMapId = 4998;

        public void SpawnWayOut(int room, Spot at)
        {
            var mapInstance = _rooms[room];
            var portal = new Portal
            {
                PortalId = ++_nextPortalId,
                SourceMapId = mapInstance.Map.MapId,
                SourceX = at.X,
                SourceY = at.Y,
                SourceMapInstanceId = mapInstance.MapInstanceId,
                DestinationMapId = WayOutMapId,
                Type = PortalType.TsNormal
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Portals.Add(portal);
                return mapInstance.SendPacketAsync(portal.GenerateGp());
            }));
        }

        public static bool IsWayOut(Portal portal) =>
            portal is { Type: PortalType.TsNormal, DestinationMapId: WayOutMapId } && portal.DestinationMapInstanceId == default;

        // Sends a player who stepped into the way home back to where they came from.
        public Task LeaveAsync(ClientSession session) => _host.ReturnAsync(session);

        public void SetMonsterLocker(int room, short count)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums.Remove(room);
            _targetLockers.Remove(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public void SetMonsterLocker(int room, short count, short countedVNum)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums[room] = countedVNum;
            _targetLockers.Remove(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public void SetTargetLocker(int room, short count)
        {
            _lockerGoals[room] = count;
            _lockers[room] = count;
            _lockerVNums.Remove(room);
            _targetLockers.Add(room);
            _pending.Add(() => _host.LockerChangedAsync(this, room));
        }

        public int LockerLeft(int room) => _lockers.GetValueOrDefault(room);

        // The kills the room's locker was set to wait for, and those it still waits for; both 0 without a locker.
        public (short Goal, short Left) LockerOf(int room) =>
            (_lockerGoals.GetValueOrDefault(room), _lockers.GetValueOrDefault(room));

        // The room's levers that an objective counts, and those still to be pulled.
        public (short Goal, short Left) LeversOf(int room)
        {
            var levers = _rooms[room].Buttons.Values.Where(CountsTowardsObjective).ToList();
            return ((short)levers.Count, (short)levers.Count(b => !b.IsOn));
        }

        private bool CountsTowardsObjective(MapButton button) =>
            _script.Definition.Objectives.Any(o => o.Kind == ObjectiveKind.UseObject && o.VNum == button.OffVNum);

        private IEnumerable<IPacket> BossBars(MapInstance room) =>
            _bosses.Keys.Where(b => b.Room == room)
                .Select(b => room.GetMonsterById(b.MonsterId))
                .OfType<MonsterComponentBundle>()
                .Where(m => m.IsAlive)
                .Select(m => (IPacket)m.GenerateRboss())
                .ToList();

        // A boss's bar is shown about once a second while it lives, and a last time with no HP left once it falls.
        private async Task ShowBossBarsAsync()
        {
            foreach (var boss in _bosses.Keys.ToList())
            {
                await OnRoom(boss.Room, () =>
                {
                    if (boss.Room.GetMonsterById(boss.MonsterId) is not { } monster)
                    {
                        _bosses.TryRemove(boss, out _);
                        return Task.CompletedTask;
                    }

                    if (!monster.IsAlive)
                    {
                        _bosses.TryRemove(boss, out _);
                    }

                    return boss.Room.SendPacketAsync(monster.GenerateRboss());
                });
            }
        }

        private const short DoorMargin = 3;

        public Spot RandomCell(int room)
        {
            var map = _rooms[room].Map;
            var cells = WalkableCells(map, DoorMargin);
            if (cells.Count == 0)
            {
                cells = WalkableCells(map, 0);
            }

            var (x, y) = cells.Count == 0 ? ((short)0, (short)0) : cells[_random.Next(0, cells.Count)];
            return new Spot(x, y);
        }

        public Spot RandomCell(int room, Spot around, short radius)
        {
            var side = (short)(2 * radius + 1);
            return _rooms[room].Map.RandomWalkableCell(_random, (short)(around.X - radius), (short)(around.Y - radius), side, side) is { } cell
                ? new Spot(cell.X, cell.Y)
                : around;
        }

        // How far from the script's start cell a player can land in the first room.
        public const short StartSpread = 4;

        // Each entry lands on its own walkable cell within StartSpread of the script's start cell.
        public Spot StartCell()
        {
            var start = new Spot(_script.Definition.StartX, _script.Definition.StartY);
            return FirstRoom is { } room ? RandomCell(room, start, StartSpread) : start;
        }

        private static List<(short X, short Y)> WalkableCells(GameObject.Map.Map map, short margin)
        {
            var cells = new List<(short X, short Y)>();
            for (var y = margin; y < map.Height - margin; y++)
            {
                for (var x = margin; x < map.Width - margin; x++)
                {
                    if (map.IsWalkable(x, y))
                    {
                        cells.Add((x, y));
                    }
                }
            }

            return cells;
        }

        public bool IsButtonOn(int room, int button) =>
            _rooms[room].Buttons.TryGetValue(button, out var placed) && placed.IsOn;

        public int TimesSwitchedOn(int room, int button) =>
            _rooms[room].Buttons.TryGetValue(button, out var placed) ? placed.TimesSwitchedOn : 0;

        public void PlaceButton(int room, int button, Spot at, short offVNum, short onVNum, bool toggles = false, ButtonKind kind = ButtonKind.Lever)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(button, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(button, MapButton.LastId);
            var mapInstance = _rooms[room];
            var placed = new MapButton
            {
                MapButtonId = button,
                PositionX = at.X,
                PositionY = at.Y,
                OffVNum = offVNum,
                OnVNum = onVNum,
                Toggles = toggles,
                Kind = kind
            };
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.Buttons[button] = placed;
                return mapInstance.SendPacketAsync(placed.GenerateIn());
            }));
            if (CountsTowardsObjective(placed))
            {
                _pending.Add(() => _host.LockerChangedAsync(this, room));
            }
        }

        public void RemoveButton(int room, int button)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
                mapInstance.Buttons.TryRemove(button, out var removed)
                    ? mapInstance.SendPacketAsync(removed.GenerateOut())
                    : Task.CompletedTask));
        }

        public void PlaceNpc(int room, short vNum, Spot at)
        {
            if (_npcMonsters.GetNpcMonster(vNum) is not { } npcMonster)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, vNum);
                return;
            }

            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var npc = mapInstance.PlaceNpc(npcMonster, at.X, at.Y);
                await mapInstance.SendPacketAsync(npc.GenerateIn());
                await _host.NpcPlacedAsync(this, mapInstance, npc);
            }));
        }

        public void PlaceItem(int room, short vNum, Spot at)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _itemThrowService.PlaceAsync(mapInstance, at, vNum)));
        }

        public void Teleport(int room, Spot from, short radius, Spot to)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var player in PlayersOf(mapInstance)
                    .Where(p => Math.Max(Math.Abs(p.PositionX - from.X), Math.Abs(p.PositionY - from.Y)) <= radius).ToList())
                {
                    await player.TeleportAsync(to.X, to.Y);
                    await BringMatesAsync(player, mapInstance, to);
                }
            }));
        }

        private static async Task BringMatesAsync(PlayerComponentBundle player, MapInstance mapInstance, Spot to)
        {
            var mates = player.Mates.Values.Where(m => m.IsTeamMember && m.Entity is { } entity && entity.MapInstance == mapInstance);
            foreach (var (mate, mateX, mateY) in MatePlacement.Arrange(to.X, to.Y, mapInstance.Map, mates.ToList()))
            {
                if (mate.Entity is { } entity)
                {
                    await entity.TeleportAsync(mateX, mateY);
                }
            }
        }

        public void Cast(int room, short vNum, short skill, Spot? spared = null)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var order = new OrderedCastComponent(skill, spared is { } cell ? (cell.X, cell.Y) : null, true);
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList())
                {
                    if (monster.World.HasComponent<OrderedCastComponent>(monster.Entity))
                    {
                        monster.World.SetComponent(monster.Entity, order);
                    }
                    else
                    {
                        monster.World.AddComponent(monster.Entity, order);
                    }
                }

                return Task.CompletedTask;
            }));
        }

        private readonly ConcurrentDictionary<Guid, Spot> _safeCircles = new();

        public IDictionary<string, object> State { get; } = new ConcurrentDictionary<string, object>();

        public void HideSafeCircle(int room, Spot at) => _safeCircles[_rooms[room].MapInstanceId] = at;

        public void ClearSafeCircle(int room) => _safeCircles.TryRemove(_rooms[room].MapInstanceId, out _);

        public void OpenSafeCircle(int room)
        {
            var mapInstance = _rooms[room];
            if (SafeCircleIn(mapInstance.MapInstanceId) is not { } at)
            {
                return;
            }

            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketAsync(SafeCircle.Shown(SafeCircle.Open, at.X, at.Y))));
        }

        public void CloseSafeCircle(int room)
        {
            var mapInstance = _rooms[room];
            ClearSafeCircle(room);
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketAsync(SafeCircle.Gone(SafeCircle.Open))));
        }

        // The cell a dowsing rod finds on that map of the run, if one is hidden there.
        public Spot? SafeCircleIn(Guid mapInstanceId) => _safeCircles.TryGetValue(mapInstanceId, out var at) ? at : null;

        public void Heal(int room, short vNum)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList())
                {
                    var healed = monster.MaxHp - monster.Hp;
                    monster.Hp = monster.MaxHp;
                    await mapInstance.SendPacketAsync(new RcPacket
                    {
                        VisualType = monster.VisualType,
                        VisualId = monster.VisualId,
                        HealAmount = healed,
                        Unknown = 0
                    });
                    if (_bosses.ContainsKey((mapInstance, (int)monster.VisualId)))
                    {
                        await mapInstance.SendPacketAsync(monster.GenerateRboss());
                    }
                }
            }));
        }

        public void ForbidSkill(int room, short skillVNum) => _rooms[room].ForbiddenSkills[skillVNum] = 0;

        public void RestSkill(int room, short vNum, short skill, TimeSpan rest)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var until = _clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(rest));
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList())
                {
                    if (mapInstance.EcsWorld.TryGetComponent<SkillCooldownComponent>(monster.Entity) is { } cooldowns)
                    {
                        cooldowns.NextUsableAt.AddOrUpdate(skill, until, (_, at) => at > until ? at : until);
                    }
                }

                return Task.CompletedTask;
            }));
        }

        public void BringEveryone(int fromRoom, int toRoom, Spot to)
        {
            var (left, arrival) = (_rooms[fromRoom], _rooms[toRoom]);
            _pending.Add(async () =>
            {
                foreach (var session in _sessionRegistry.GetClientSessionsByMapInstance(left.MapInstanceId)
                    .Where(s => s.HasPlayerEntity).ToList())
                {
                    await _host.MoveAsync(session, arrival, to.X, to.Y);
                }
            });
        }

        public void SendOut(int room, Spot from, short radius)
        {
            var mapInstance = _rooms[room];
            _pending.Add(async () =>
            {
                foreach (var session in _sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId)
                    .Where(s => s.HasPlayerEntity
                        && Math.Max(Math.Abs(s.Character.PositionX - from.X), Math.Abs(s.Character.PositionY - from.Y)) <= radius)
                    .ToList())
                {
                    await _host.ReturnAsync(session);
                }
            });
        }

        public void AddLives(short lives) => _pending.Add(() => _host.LivesAddedAsync(this, lives));

        public void TeleportRandomPlayers(int room, short count, Spot to, Game18NConstString? says = null, bool withMates = false)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var standing = PlayersOf(mapInstance).Where(p => p.IsAlive).ToList();
                for (var picked = 0; picked < count && standing.Count > 0; picked++)
                {
                    var player = standing[_random.Next(0, standing.Count)];
                    standing.Remove(player);
                    await player.TeleportAsync(to.X, to.Y);
                    if (withMates)
                    {
                        await BringMatesAsync(player, mapInstance, to);
                    }

                    if (says is { } line)
                    {
                        await mapInstance.SendPacketAsync(player.GenerateSayi(SayColorType.Default, line));
                    }
                }
            }));
        }

        // Before the swallow the client's screen darkens (guri 37 2) and the monster's dialog opens; when it closes
        // the screen comes back (guri 37 3) after a guri 36 whose number differs from swallow to swallow.
        private const GuriPacketType DevourScreen = (GuriPacketType)37;
        private const GuriPacketType DevourView = (GuriPacketType)36;
        private const uint ScreenDark = 2;
        private const uint ScreenBack = 3;

        public void Devour(int room, short vNum, short count, Spot to, int dialog, short card)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var monsters = mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList();
                if (monsters.Count == 0)
                {
                    return;
                }

                var monster = monsters[0];

                var standing = PlayersOf(mapInstance).Where(p => p.IsAlive).ToList();
                var swallowed = new List<PlayerComponentBundle>();
                while (swallowed.Count < count && standing.Count > 0)
                {
                    var player = standing[_random.Next(0, standing.Count)];
                    standing.Remove(player);
                    swallowed.Add(player);
                }

                foreach (var player in swallowed)
                {
                    await player.SendPacketAsync(new GuriPacket { Type = DevourScreen, Argument = ScreenDark });
                    await player.SendPacketAsync(new NpcReqPacket { Type = VisualType.Monster, TargetId = monster.VisualId, Data = dialog });
                }

                foreach (var player in swallowed)
                {
                    await player.TeleportAsync(to.X, to.Y);
                    await _host.AfflictAsync(player, card);
                    foreach (var mate in player.Mates.Values.Where(m => m.IsTeamMember && m.Entity is { } entity && entity.MapInstance == mapInstance).ToList())
                    {
                        if (mate.Entity is { } entity)
                        {
                            await entity.TeleportAsync(to.X, to.Y);
                        }
                    }
                }
            }));
        }

        public void CloseDevour(int room, Spot at, short radius)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var view = (uint)_random.Next(1, short.MaxValue);
                foreach (var player in PlayersOf(mapInstance)
                    .Where(p => Math.Max(Math.Abs(p.PositionX - at.X), Math.Abs(p.PositionY - at.Y)) <= radius).ToList())
                {
                    await player.SendPacketAsync(new NpcReqPacket { Type = VisualType.Map, TargetId = -1, Data = null });
                    await player.SendPacketAsync(new GuriPacket { Type = DevourView, Argument = view });
                    await player.SendPacketAsync(new GuriPacket { Type = DevourScreen, Argument = ScreenBack });
                }
            }));
        }

        public void Say(int room, short vNum, Game18NConstString line)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketsAsync(mapInstance.EnumerateMonsters()
                .Where(m => m.VNum == vNum && m.IsAlive)
                .Select(m => (IPacket)m.GenerateSayi(SayColorType.Default, line))
                .ToList())));
        }

        public Task DialogClosedAsync(long characterId) => RunAsync(() => CloseDialogAsync(characterId));

        private async Task CloseDialogAsync(long characterId)
        {
            if (EndState != null || _abandoned || !_openDialogs.Remove(characterId, out var closed)
                || !_closedDialogs.Add(closed))
            {
                return;
            }

            Advance(ObjectiveKind.Conversation, (short)closed.Dialog);

            if (_roomDialogs.TryGetValue(closed.Room, out var shown) && shown == closed.Dialog)
            {
                _roomDialogs.Remove(closed.Room);
            }

            var closedRoom = _rooms[closed.Room];
            _pending.Add(() => OnRoom(closedRoom, () =>
            {
                foreach (var monster in closedRoom.EnumerateMonsters())
                {
                    if (monster.Dialog == closed.Dialog)
                    {
                        monster.Dialog = null;
                    }
                }

                return Task.CompletedTask;
            }));

            if (_openDialogs.Count == 0)
            {
                ResumeClock();
            }

            await CallScriptAsync(run => _script.OnDialogClosed(run, closed.Room, closed.Dialog));
            if (EndState == null && !_abandoned && !_roomDialogs.ContainsKey(closed.Room)
                && _heldClears.Remove(closed.Room)
                && (_lockers.ContainsKey(closed.Room) || _aliveByRoom.GetValueOrDefault(closed.Room) == 0))
            {
                await RoomClearedAsync(closed.Room);
            }
        }

        // A talk can offer to take an NPC of the player's room along as a partner. The client closes
        // the talk on that answer without sending the usual close, so the answer closes it here.
        public Task CompanionAnsweredAsync(PlayerComponentBundle player, short vNum,
            Func<NpcComponentBundle, Task<bool>> join)
        {
            var characterId = player.CharacterId;
            var mapInstanceId = player.MapInstance.MapInstanceId;
            return RunAsync(async () =>
            {
                if (EndState != null || _abandoned || RoomOf(mapInstanceId) is not { } room
                    || !_openDialogs.TryGetValue(characterId, out var open) || open.Room != room)
                {
                    return;
                }

                var mapInstance = _rooms[room];
                if (mapInstance.FindNpc(npc => npc.VNum == vNum && npc.IsAlive
                        && (npc.LeaderId == 0 || npc.LeaderId == characterId)) is not { } companion)
                {
                    return;
                }

                var companionId = (int)companion.VisualId;
                _pending.Add(() => OnRoom(mapInstance, async () =>
                {
                    if (mapInstance.GetNpcById(companionId) is not { IsAlive: true } stillThere || stillThere.VNum != vNum
                        || !await join(stillThere) || !mapInstance.RemoveNpc(stillThere))
                    {
                        return;
                    }

                    _escorts.Remove((mapInstance, companionId));
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = companionId });
                }));
                await CloseDialogAsync(characterId);
            });
        }

        public Task UseButtonAsync(Guid mapInstanceId, int button, long userId)
        {
            return RunAsync(async () =>
            {
                var room = RoomOf(mapInstanceId);
                if (room == null || EndState != null || _abandoned
                    || (_clockEndsAt is { } endsAt && _clockPausedAt == null && _clock.GetCurrentInstant() >= endsAt)
                    || !_rooms[room.Value].Buttons.TryGetValue(button, out var used)
                    || (used.IsOn && !used.Toggles))
                {
                    return;
                }

                used.IsOn = !used.IsOn;
                if (used.IsOn)
                {
                    used.TimesSwitchedOn++;
                    Advance(ObjectiveKind.UseObject, used.OffVNum);
                }

                var mapInstance = _rooms[room.Value];
                _pending.Add(() => OnRoom(mapInstance, async () =>
                {
                    if (used.Kind == ButtonKind.Key)
                    {
                        mapInstance.Buttons.TryRemove(button, out _);
                        await mapInstance.SendPacketAsync(new ServerGetPacket { VisualType = VisualType.Player, VisualId = userId, ItemId = button });
                        return;
                    }

                    await mapInstance.SendPacketAsync(used.GenerateOut());
                    await mapInstance.SendPacketAsync(used.GenerateIn());
                    if (used.Kind == ButtonKind.Sculpture || !_host.AnnouncesLeverPulls)
                    {
                        return;
                    }

                    await mapInstance.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LeverHasBeenPulled));
                }));
                if (CountsTowardsObjective(used))
                {
                    _pending.Add(() => _host.LockerChangedAsync(this, room.Value));
                    if (used.IsOn)
                    {
                        _pending.Add(() => _host.GoalCountedAsync(this, room.Value));
                    }
                }

                await CallScriptAsync(run => _script.OnButtonUsed(run, room.Value, button));
            });
        }

        // Loser Mode runs on a longer clock, and the time a script adds or takes scales with it.
        public int ClockScale { get; set; } = 1;

        public bool IsLoserMode { get; set; }

        public void StartClock(TimeSpan limit)
        {
            _clockLimit = Duration.FromTimeSpan(limit * ClockScale);
            if (AwaitsStart)
            {
                _clockPausedAt ??= _clock.GetCurrentInstant();
            }

            _clockEndsAt = (_clockPausedAt ?? _clock.GetCurrentInstant()).Plus(_clockLimit);
            BroadcastClock();
        }

        // Until the start is confirmed, the way out of the first room asks the player who opened the run
        // whether to start, and the clock waits. A player who joined them is told they cannot move yet
        // and stays. Every yes from the first room lets its player through; only the first starts the clock.
        public async Task<bool> AskToStartAsync(ClientSession session)
        {
            var asked = false;
            await RunAsync(() =>
            {
                if (!AwaitsStart || EndState != null || _abandoned || !session.HasPlayerEntity
                    || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom)
                {
                    return Task.CompletedTask;
                }

                asked = true;
                if (!MayStart(session))
                {
                    var player = session.Character;
                    _pending.Add(() => session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotMoveBeforeStart)));
                    return Task.CompletedTask;
                }

                _pending.Add(() => session.SendPacketAsync(new DlgiPacket
                {
                    YesPacket = new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry },
                    NoPacket = new RStartPacket { IsWrittenWithoutHash = true },
                    Question = Game18NConstString.WantEnterFirstRoom
                }));
                return Task.CompletedTask;
            });
            return asked;
        }

        public async Task<bool> ConfirmStartAsync(ClientSession session)
        {
            var confirmed = false;
            await RunAsync(() =>
            {
                if (!_host.AsksToStart || EndState != null || _abandoned || !session.HasPlayerEntity
                    || RoomOf(session.Character.MapInstance.MapInstanceId) is not { } room || room != FirstRoom
                    || (!_startConfirmed && !MayStart(session)))
                {
                    return Task.CompletedTask;
                }

                confirmed = true;
                var starting = !_startConfirmed;
                _startConfirmed = true;
                if (starting && _clockPausedAt is { } heldSince && _clockEndsAt is { } endsAt)
                {
                    var now = _clock.GetCurrentInstant();
                    _clockEndsAt = endsAt.Plus(now - heldSince);
                    _clockPausedAt = _openDialogs.Count > 0 ? now : null;
                    BroadcastClock();
                    if (HeldForTalk)
                    {
                        FreezeClock();
                    }
                }

                if (_host.DrawsRoomMap && _script.Definition.Rooms.FirstOrDefault(r => r.Key == room) is { } first)
                {
                    var cell = GenerateRoom(first);
                    _pending.Add(() => session.SendPacketAsync(cell));
                }

                return Task.CompletedTask;
            });
            return confirmed;
        }

        // The player who opened the run starts it; once they have left it, whoever is still there may.
        private bool MayStart(ClientSession session) =>
            _opener is not { } opener || opener == session.Character.CharacterId
            || !Players().Any(p => p.HasPlayerEntity && p.Character.CharacterId == opener);

        public void AddClockTime(TimeSpan extra)
        {
            if (_clockEndsAt is not { } endsAt)
            {
                return;
            }

            // The traces raise the limit only when the time left goes past it: 14 s left of 180 became 74 s
            // left of 180, 95 s left of 180 became 195 s left of 195.
            var added = Duration.FromTimeSpan(extra * ClockScale);
            _clockEndsAt = endsAt.Plus(added);
            var left = _clockEndsAt.Value - (_clockPausedAt ?? _clock.GetCurrentInstant());
            if (left > _clockLimit)
            {
                _clockLimit = left;
            }
            BroadcastClock();
            if (HeldForTalk)
            {
                FreezeClock();
            }
        }

        // Official runs hold the clock while a talk is open, but one left open past about 30 s let it run on.
        private static readonly Duration TalkPauseLimit = Duration.FromSeconds(30);

        private void PauseClock()
        {
            if (_clockEndsAt == null || _clockPausedAt != null || EndState != null)
            {
                return;
            }

            _clockPausedAt = _clock.GetCurrentInstant();
            BroadcastClock();
            FreezeClock();
        }

        // The client keeps counting a clock down on its own unless told to stand still, and a clock it
        // is sent starts it again, so a paused clock is held still every tick.
        private void FreezeClock() => _pending.Add(() => BroadcastAsync(Hold));

        private static GuriPacket Hold => new() { Type = GuriPacketType.FreezeTimer, Argument = 8 };

        private bool HeldForTalk => _clockPausedAt != null && _openDialogs.Count > 0;

        private void ResumeClock()
        {
            if (AwaitsStart)
            {
                return;
            }

            if (_clockPausedAt is not { } pausedAt || _clockEndsAt is not { } endsAt)
            {
                _clockPausedAt = null;
                return;
            }

            var paused = _clock.GetCurrentInstant() - pausedAt;
            _clockEndsAt = endsAt.Plus(paused < TalkPauseLimit ? paused : TalkPauseLimit);
            _clockPausedAt = null;
            BroadcastClock();
        }

        private void BroadcastClock()
        {
            _clockBroadcastQueued = true;
            var packet = GenerateClock();
            _pending.Add(() => BroadcastAsync(packet));
        }

        public void StartRoomClock(int room, TimeSpan length)
        {
            var start = _roomClockStarts[room] = _roomClockStarts.GetValueOrDefault(room) + 1;
            _roomClocks[room] = new RoomClock(start, Elapsed + length);
            var mapInstance = _rooms[room];
            var deciseconds = (int)(length.TotalMilliseconds / 100);
            _pending.Add(() => mapInstance.SendPacketAsync(new EventPacket
            {
                Type = EventPacketType.RedTimer,
                Parameter = deciseconds,
                SecondParameter = deciseconds
            }));
        }

        public void StopRoomClock(int room)
        {
            _roomClocks.Remove(room);
            var mapInstance = _rooms[room];
            _pending.Add(() => mapInstance.SendPacketAsync(new EventPacket
            {
                Type = EventPacketType.RedTimer,
                State = EventTimerState.Stopped
            }));
        }

        public RoomClock? RoomClockOf(int room) => _roomClocks.TryGetValue(room, out var clock) ? clock : null;

        public void Dialog(int room, int dialog)
        {
            var mapInstance = _rooms[room];
            if (!_closedDialogs.Contains((room, dialog)))
            {
                _roomDialogs[room] = dialog;
            }

            if (PlayersOf(mapInstance).Any())
            {
                PauseClock();
            }

            _pending.Add(async () =>
            {
                foreach (var player in PlayersOf(mapInstance).ToList())
                {
                    await ShowDialogAsync(player, room, dialog);
                }
            });
        }

        private Task ShowDialogAsync(PlayerComponentBundle player, int room, int dialog)
        {
            _openDialogs[player.CharacterId] = (room, dialog);
            return player.SendPacketAsync(new NpcReqPacket
            {
                Type = VisualType.Player,
                TargetId = player.CharacterId,
                Data = dialog
            });
        }

        public void ShowCountdown(int room, TimeSpan length)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => _host.CountdownAsync(this, mapInstance, length));
        }

        public bool CallFighters(int room) => _host.CallFighters(this, _rooms[room]);

        public void OpenBout(int room) => _host.OpenBout(this, _rooms[room]);

        public int FightersStanding(int room) => _host.FightersStanding(this, _rooms[room]);

        public void EndBout(int room) => _host.EndBout(this, _rooms[room]);

        // Work a host starts from a script verb; it runs once the script's step has returned.
        public void Queue(Func<Task> work) => _pending.Add(work);

        public void Message(Game18NConstString message)
        {
            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Default, message)));
        }

        public void Message(Game18NConstString message, long value)
        {
            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Default, message, 4, value)));
        }

        public void Message(LanguageKey message, params object[] arguments)
        {
            _pending.Add(async () =>
            {
                foreach (var session in Players().ToList())
                {
                    // The client holds no text for these lines, so the i18n msgi cannot carry them.
#pragma warning disable CS0618
                    await session.SendPacketAsync(new MsgPacket
                    {
                        Type = MessageType.Default,
                        Message = _gameLanguage[message, session.Account.Language, arguments]
                    });
#pragma warning restore CS0618
                }
            });
        }

        public void Objective(int room, LanguageKey objective)
        {
            _roomObjectives[room] = objective;
            var missionStarted = new RsfmPacket
            {
                TimeSpaceId = _script.Definition.Id, Type = RsfmPacketType.RoomMissionStarted, Width = 0, Height = 0
            };
            foreach (var session in SessionsIn(room))
            {
                _pending.Add(async () =>
                {
                    await ShowObjectiveAsync(session, objective);
                    await session.SendPacketAsync(missionStarted);
                });
            }
        }

        private IEnumerable<ClientSession> SessionsIn(int room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(_rooms[room].MapInstanceId).Where(s => s.HasPlayerEntity).ToList();

        private Task ShowObjectiveAsync(ClientSession session, LanguageKey objective)
        {
            _showingObjective.Add(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = _gameLanguage[objective, session.Account.Language] });
        }

        private Task HideObjectiveAsync(ClientSession session)
        {
            _showingObjective.Remove(session.Character.CharacterId);
            return session.SendPacketAsync(new SinfoPacket { Message = string.Empty });
        }

        public void Announce(int room, Game18NConstString message)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketAsync(I18NPackets.Msgi(MessageType.Center, message))));
        }

        public void Message(int room, Game18NConstString message)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => mapInstance.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message))));
        }

        public void Message(int room, LanguageKey message, params object[] arguments)
        {
            _pending.Add(async () =>
            {
                foreach (var session in SessionsIn(room))
                {
#pragma warning disable CS0618
                    await session.SendPacketAsync(new MsgPacket
                    {
                        Type = MessageType.Default,
                        Message = _gameLanguage[message, session.Account.Language, arguments]
                    });
#pragma warning restore CS0618
                }
            });
        }

        public void CompleteKillAll()
        {
            if (!_script.Definition.KillsAllMonsters || _killedAll || EndState != null)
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
        public void Succeed()
        {
            if (!_protectedNpcFell)
            {
                End(EndStateType.Success);
            }
        }

        // Each player opens the reward chest of a successful run once.
        public bool TryOpenChest(long characterId) =>
            EndState == EndStateType.Success && _chestsOpened.TryAdd(characterId, 0);

        public void Fail() => End(EndStateType.Fail);

        public void RunOutOfLives() => End(EndStateType.LivesExhausted);

        private void End(EndStateType state)
        {
            if (EndState != null)
            {
                return;
            }

            EndState = state;
            if (state == EndStateType.Success)
            {
                WinningKillDamage = _dying;
            }

            PercentOfClockLeft = PercentOfClockLeftNow();
            _clockEndsAt = null;
            _clockPausedAt = null;
            _scheduled.Clear();
            _delayed.Clear();
            _returnAt = _clock.GetCurrentInstant().Plus(state == EndStateType.Timeout ? TimeoutReturnDelay : Duration.FromTimeSpan(_host.ReturnDelay));
            foreach (var room in _rooms.Values)
            {
                room.IsPvp = false;
            }

            _pending.Add(() =>
            {
                _endingApplied = true;
                return _host.EndedAsync(this, state);
            });
        }

        // A player's first room shows them every room and opens the map; a room found later is
        // filled in for the whole run.
        // True when this is the player's first sight of the room map, which then still needs its window.
        private bool DrawRoomMap(ClientSession session, int room, bool discovered)
        {
            var rooms = _script.Definition.Rooms;
            if (!_host.DrawsRoomMap || rooms.FirstOrDefault(r => r.Key == room) is not { } current)
            {
                return false;
            }

            var firstSight = _shownRoomMap.Add(session.Character.CharacterId);
            var packets = new List<IPacket>();
            if (firstSight)
            {
                packets.AddRange(rooms.Select(GenerateRoom));
            }
            else if (discovered)
            {
                var found = GenerateRoom(current);
                _pending.Add(() => BroadcastAsync(found));
            }

            packets.Add(new RsfpPacket { MapX = current.IndexX, MapY = current.IndexY });
            _pending.Add(() => session.SendPacketsAsync(packets));
            return firstSight;
        }

        // The window is as wide and as tall as the grid the rooms are drawn on.
        public RsfmPacket GenerateRoomMapWindow(RsfmPacketType type)
        {
            var rooms = _script.Definition.Rooms;
            return new RsfmPacket
            {
                TimeSpaceId = _script.Definition.Id,
                Type = type,
                Width = (short)(rooms.Count == 0 ? 0 : rooms.Max(r => r.IndexX) + 1),
                Height = (short)(rooms.Count == 0 ? 0 : rooms.Max(r => r.IndexY) + 1)
            };
        }

        private RsfnPacket GenerateRoom(InstanceRoom room) => new()
        {
            MapIndexX = room.IndexX,
            MapIndexY = room.IndexY,
            IsUnvisited = !_visited.Contains(room.Key)
        };

        // The window with the run's lives and objective counters. Packet traces show the kill-everything goal
        // pending from the start and done once met.
        private MinfoPacket? GenerateMissionInfo()
        {
            if (_host.MissionLives is not { } lives)
            {
                return null;
            }

            var objectives = _script.Definition.Objectives;
            var definition = _script.Definition;
            return new MinfoPacket
            {
                KillAllMonsters = !definition.KillsAllMonsters ? MinfoObjectiveState.None
                    : _killedAll ? MinfoObjectiveState.Completed : MinfoObjectiveState.Pending,
                GoToExit = _hasExit,
                KillMonster = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.KillMonster)),
                CollectItem = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.CollectItem)),
                Conversation = Talks(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.Conversation)),
                InteractObjects = Counter(objectives.FirstOrDefault(o => o.Kind == ObjectiveKind.UseObject)),
                ProtectNpc = definition.ProtectsNpc,
                MaxLives = lives
            };

            MinfoObjectiveSubPacket Counter(InstanceObjective? objective) => objective == null
                ? MinfoObjectiveSubPacket.None
                : new MinfoObjectiveSubPacket
                {
                    Vnum = objective.VNum,
                    Current = Done(objective),
                    Total = objective.Count
                };

            // The talk counter carries no vnum.
            MinfoConversationSubPacket Talks(InstanceObjective? objective) => objective == null
                ? MinfoConversationSubPacket.None
                : new MinfoConversationSubPacket { Had = Done(objective), Total = objective.Count };

            int Done(InstanceObjective objective) =>
                Math.Min(objective.Count, _objectiveProgress.GetValueOrDefault((objective.Kind, objective.VNum)));
        }

        private Task BroadcastMissionInfoAsync() =>
            EndState == null && GenerateMissionInfo() is { } missionInfo ? BroadcastAsync(missionInfo) : Task.CompletedTask;

        private int PercentOfClockLeftNow()
        {
            if (_clockEndsAt is not { } endsAt || _clockLimit <= Duration.Zero)
            {
                return 0;
            }

            var left = endsAt - (_clockPausedAt ?? _clock.GetCurrentInstant());
            return (int)Math.Clamp(Math.Floor(100 * left.TotalMilliseconds / _clockLimit.TotalMilliseconds), 0, 100);
        }

        private EventPacket GenerateClock()
        {
            var endsAt = _clockEndsAt ?? _clock.GetCurrentInstant();
            var remaining = Math.Max(0, (endsAt - (_clockPausedAt ?? _clock.GetCurrentInstant())).TotalMilliseconds);
            return new EventPacket
            {
                Type = EventPacketType.TSTimer,
                // The client keeps a waiting clock off screen, so it cannot count down before the start.
                State = AwaitsStart ? EventTimerState.Waiting : EventTimerState.Running,
                Parameter = (int)(remaining / 100),
                SecondParameter = (int)(_clockLimit.TotalMilliseconds / 100)
            };
        }

        private int? RoomOf(Guid mapInstanceId)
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

        public IEnumerable<ClientSession> Players() =>
            _rooms.Values.SelectMany(room => _sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId));

        public async Task BroadcastAsync(IPacket packet)
        {
            foreach (var room in _rooms.Values)
            {
                await room.SendPacketAsync(packet);
            }
        }

        private async Task ReturnEveryoneAsync()
        {
            foreach (var session in Players().ToList())
            {
                await _host.ReturnAsync(session);
            }
        }

        // A script that throws or never returns is abandoned: a stuck script cannot be stopped,
        // so its verbs are shut off, the run fails, and everyone is sent back as after any
        // other ending.
        private void Abandon()
        {
            _abandoned = true;
            if (!_endingApplied)
            {
                // The ending was asked for but never reached the players, so the failure replaces it.
                EndState = null;
            }

            End(EndStateType.Fail);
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

        // Work left on a room's queue by an abandoned run must not land after the failure.
        private Task OnRoom(MapInstance room, Func<Task> action) =>
            room.Executor.RunAsync(() => _abandoned ? Task.CompletedTask : action());

        // Triggers and the work they ask for run one at a time, in the order they were raised. The work
        // is carried out once the script has returned, so a script never sees the run half-applied.
        private Task RunAsync(Func<Task> trigger)
        {
            if (Running.Value != this)
            {
                if (!MapExecutor.IsInsideAny)
                {
                    return Enqueue(trigger);
                }

                // A packet handler gives its map back while it waits for its trigger's turn.
                if (MapExecutor.CanStepAway)
                {
                    return MapExecutor.StepAwayAsync(() => Enqueue(trigger));
                }
            }

            // Work on a map's executor, or one of this run's own triggers, may be what a trigger ahead in
            // the queue is waiting for, so it queues the trigger without waiting for it or lending it its hold.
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

            return Task.CompletedTask;
        }

        private Task Enqueue(Func<Task> trigger)
        {
            lock (_queueLock)
            {
                _queue = _queue.ContinueWith(_ => RunTriggerAsync(trigger), CancellationToken.None,
                    TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
                return _queue;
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
                    if (!_abandoned)
                    {
                        Abandon();
                    }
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
