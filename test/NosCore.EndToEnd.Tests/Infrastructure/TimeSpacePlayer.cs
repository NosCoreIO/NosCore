//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NosCore.Database.Entities;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Movement;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Plays a time-space as a player who knows nothing of its script: it fights every monster it sees, uses every
    // object, answers every dialog and question, and tries each door it has not been through, the exit once the
    // run lets it. Time only moves when it moves the channel's clock, so a waiting room costs nothing.
    // A raid draws no room map, so there each map is a room, and the run is won when the boss banner shows. Its
    // boss is left for last: the stand-in maps have no walls, so it could otherwise be reached before the tests
    // and waves that lead to it, which the real maps keep it behind.
    public sealed class TimeSpacePlayer(TestClient client, int channel, bool raid = false, short? boss = null)
    {
        // How long the boss is left alone once seen, so that the timed waves and tests before it come first.
        private static readonly TimeSpan BossDelay = TimeSpan.FromMinutes(5);
        private TimeSpan? _bossSeen;

        private const int Stride = 4;
        private static readonly TimeSpan StrideTime = TimeSpan.FromMilliseconds(700);
        private static readonly TimeSpan PortalPause = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan HitPause = TimeSpan.FromMilliseconds(800);
        private const int MaxPickUpTries = 3;
        private static readonly TimeSpan IdlePause = TimeSpan.FromSeconds(10);
        // Past the room's red clock, so that what it runs at its end has run when the wait is over.
        private static readonly TimeSpan PastTheRedClock = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan RedClockStopWait = TimeSpan.FromSeconds(30);
        // A run answers a closed talk or a used object on its next one-second tick, and counts a room as cleared on the
        // first tick 1.5 s after its last fall.
        private static readonly TimeSpan AnswerTime = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan ClearTime = TimeSpan.FromSeconds(2.5);
        private static readonly TimeSpan AnswerSent = TimeSpan.FromSeconds(1);
        private TimeSpan? _answered;
        private int _askedAt;
        private const int RetraceAfter = 6;
        // A skill with a cast time has its ct sent as soon as its use is handled.
        private static readonly TimeSpan CastAnnounced = TimeSpan.FromSeconds(1);
        private TimeSpan? _castTime;
        private int _uncast;

        private short _map;
        private (short X, short Y) _position;
        private (long X, long Y) _room = (-1, -1);
        private readonly Dictionary<long, InPacket> _monsters = new();
        private readonly HashSet<long> _unreachable = new();
        private readonly HashSet<long> _retried = new();
        private readonly Dictionary<long, InPacket> _objects = new();
        private readonly Dictionary<long, DropPacket> _drops = new();
        private readonly Dictionary<long, int> _pickUpTries = new();
        private readonly Dictionary<int, GpPacket> _portals = new();
        private readonly List<long> _talks = new();
        private readonly List<DlgiPacket> _questions = new();
        private readonly List<string> _log = new();
        private IPacket? _end;
        private int _read;

        public HashSet<(long X, long Y)> Rooms { get; } = new();

        public int Kills { get; private set; }

        private readonly Dictionary<string, TimeSpan> _spent = new();

        private TimeSpan _elapsed;
        private TimeSpan _lastHit = TimeSpan.MinValue;
        private TimeSpan _lastDoor = TimeSpan.MinValue;
        private TimeSpan? _redClockEnds;
        private TimeSpan? _runClockEnds;

        private Task AdvanceAsync(string what, TimeSpan by)
        {
            _spent[what] = _spent.GetValueOrDefault(what) + by;
            _elapsed += by;
            return Harness.Stack.AdvanceClockAsync(channel, by);
        }

        private async Task<short> EnterAsync(IPacket entry)
        {
            Read();
            var home = _map;
            await client.SendAsync(entry);
            await client.ExpectAsync<AtPacket>(p => p.CharacterId == client.CharacterId && p.MapId != home, "the first room");
            await Task.Delay(500);
            Read();
            return home;
        }

        // The server holds a hit back for its skill's cast time, announced by a ct, and every later packet of the
        // client waits behind it, so the cast is waited out on the channel's clock instead. A hit the server refuses
        // has no ct; waiting for one no longer than the cast lasts costs no more than the cast would have.
        private async Task WaitOutCastAsync(int sent)
        {
            if (_castTime == TimeSpan.Zero)
            {
                return;
            }

            var cast = await client.WaitSinceAsync<CtPacket>(sent, p => p.VisualType == VisualType.Player && p.VisualId == client.CharacterId,
                _castTime ?? CastAnnounced);
            if (cast == null)
            {
                if (_castTime == null && ++_uncast >= 3)
                {
                    _castTime = TimeSpan.Zero;
                }

                return;
            }

            if (_castTime == null)
            {
                await using var context = Harness.Database.CreateContext();
                var tenths = await context.Set<Skill>().AsNoTracking().Where(s => s.SkillVNum == cast.SkillId).Select(s => s.CastTime).SingleAsync();
                _castTime = TimeSpan.FromMilliseconds(Math.Max(0, tenths - 1) * 100);
            }

            await AdvanceAsync("casting", _castTime.Value);
        }

        // Moves the clock only as far as it takes for that much time to have passed since the mark.
        private Task WaitOutAsync(string what, TimeSpan since, TimeSpan needed) =>
            since == TimeSpan.MinValue || _elapsed - since >= needed ? Task.CompletedTask : AdvanceAsync(what, needed - (_elapsed - since));

        private void ExpectAnswer(TimeSpan within)
        {
            _answered = _elapsed + within;
            _askedAt = client.Mark();
        }

        // A player sees what their last act brought before they pick a door.
        private async Task<bool> SeeAnswerAsync()
        {
            if (_answered is not { } answered)
            {
                return false;
            }

            _answered = null;
            if (answered > _elapsed)
            {
                await AdvanceAsync("answers", answered - _elapsed);
            }

            // The tick runs on the world's own time and may bring nothing, so it gets a moment of real time.
            await client.WaitSinceAsync<IPacket>(_askedAt, p => p is GpPacket or RsfnPacket or NpcReqPacket or ScorePacket
                || p is InPacket { VisualType: VisualType.Monster }, AnswerSent);
            await SettleAsync();
            return true;
        }

        // Starts the run and lets its clock run out, then waits to be sent back to the stone.
        public async Task LetTimeOutAsync(short stoneX, short stoneY)
        {
            var home = await EnterAsync(new TreqPacket { X = stoneX, Y = stoneY, StartPress = true });
            await AnswerAsync();
            // The clock starts once the first door's question is answered.
            if (_portals.Values.FirstOrDefault(p => !p.IsDisabled && p.PortalType is PortalType.TsNormal or PortalType.Open) is { } door)
            {
                await WalkToAsync(door.SourceX, door.SourceY);
                await AdvanceAsync("doors", PortalPause);
                await client.SendAsync(new PreqPacket());
                await Task.Delay(1000);
            }

            Stopwatch? caughtUp = null;
            for (var waited = 0; _map != home; waited++)
            {
                if (await AnswerAsync())
                {
                    continue;
                }

                if (waited <= 30)
                {
                    await AdvanceAsync("timing out", TimeSpan.FromSeconds(30));
                    await SettleAsync();
                    continue;
                }

                // The world ticks on its own time, and these steps come faster than it handles them, so once the
                // clock is well past the end it gets real time to catch up.
                caughtUp ??= Stopwatch.StartNew();
                if (caughtUp.Elapsed > TimeSpan.FromSeconds(20))
                {
                    throw new TimeoutException("The run did not time out: " + Describe());
                }

                await AdvanceAsync("timing out", TimeSpan.FromSeconds(1));
                await Task.Delay(250);
                await SettleAsync();
            }

            _end = null;
            Rooms.Clear();
        }

        // Ends every talk and answers every question; true when there was something to answer.
        private async Task<bool> AnswerAsync()
        {
            Read();
            if (_talks.Count == 0 && _questions.Count == 0)
            {
                return false;
            }

            foreach (var npc in _talks)
            {
                await client.SendAsync(new NrunPacket
                {
                    Runner = NrunRunnerType.FinishedTSDialog, Type = 0, VisualType = VisualType.Npc, VisualId = npc
                });
            }

            foreach (var question in _questions)
            {
                var answer = question.YesPacket is RStartPacket ? question.YesPacket
                    : question.NoPacket is RStartPacket ? new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry }
                    : question.YesPacket;
                if (answer != null)
                {
                    await client.SendAsync(answer);
                }
            }

            if (_talks.Count > 0)
            {
                ExpectAnswer(AnswerTime);
            }

            _talks.Clear();
            _questions.Clear();
            await SettleAsync();
            return true;
        }

        public Task<IPacket> PlayAsync(short stoneX, short stoneY, ISet<short> wantedDrops, TimeSpan limit, bool loserMode = false) =>
            PlayAsync(loserMode ? new WreqPacket { Value = WreqPacketType.InstanceEntryLoserMode }
                : new TreqPacket { X = stoneX, Y = stoneY, StartPress = true }, wantedDrops, limit);

        public async Task<IPacket> PlayAsync(IPacket entry, ISet<short> wantedDrops, TimeSpan limit)
        {
            await EnterAsync(entry);

            var taken = new HashSet<((long, long), int)>();
            var edges = new Dictionary<((long, long), int), (long, long)>();
            var doors = new Dictionary<(long, long), List<int>>();
            var used = new HashSet<((long, long), long)>();
            var exitRefused = 0;
            var retraced = 0;
            ((long, long) From, int Door)? going = null;
            var played = Stopwatch.StartNew();
            var idle = 0;
            while (_end == null)
            {
                if (played.Elapsed > limit || idle > 60)
                {
                    throw new TimeoutException("The run did not end: " + Describe());
                }

                Read();
                Rooms.Add(_room);
                if (going is { } went && _room != went.From)
                {
                    edges[went] = _room;
                    going = null;
                }

                if (await AnswerAsync())
                {
                    continue;
                }

                var bossDue = _elapsed - _bossSeen >= BossDelay;
                var monster = _monsters.Values.Where(m => !_unreachable.Contains(m.VisualId) && (bossDue || !IsBoss(m)))
                    .OrderBy(m => bossDue && IsBoss(m) ? 0 : 1).ThenBy(m => Distance(m.PositionX, m.PositionY)).FirstOrDefault();
                if (monster != null)
                {
                    if (!_retried.Contains(monster.VisualId))
                    {
                        idle = 0;
                    }

                    await WalkNextToAsync(monster.PositionX, monster.PositionY);
                    for (var hit = 0; hit < 5 && _monsters.ContainsKey(monster.VisualId); hit++)
                    {
                        await WaitOutAsync("hits", _lastHit, HitPause);
                        _lastHit = _elapsed;
                        var casting = client.Mark();
                        await client.SendAsync(new UseSkillPacket { CastId = 0, TargetVisualType = VisualType.Monster, TargetId = monster.VisualId });
                        await WaitOutCastAsync(casting);
                        await SettleAsync();
                    }

                    if (_monsters.ContainsKey(monster.VisualId))
                    {
                        _unreachable.Add(monster.VisualId);
                        _log.Add($"monster {monster.VNum} at {monster.PositionX},{monster.PositionY} did not fall, hit from {_position.X},{_position.Y}");
                    }
                    else
                    {
                        Kills++;
                        if (_monsters.Count == 0)
                        {
                            ExpectAnswer(ClearTime);
                        }
                    }

                    continue;
                }

                var thing = _objects.Values.FirstOrDefault(o => !_drops.ContainsKey(o.VisualId) && used.Add((_room, o.VisualId)));
                if (thing != null)
                {
                    idle = 0;
                    await WalkNextToAsync(thing.PositionX, thing.PositionY);
                    var asking = client.Mark();
                    await client.SendAsync(new GetPacket { PickerType = VisualType.Player, PickerId = client.CharacterId, VisualId = thing.VisualId });
                    var delay = await client.WaitAsync<DelayPacket>(_ => true, TimeSpan.FromSeconds(2));
                    if (delay != null && client.Since<DelayPacket>(asking).Any())
                    {
                        await AdvanceAsync("objects", TimeSpan.FromMilliseconds(delay.Delay + 300));
                        if (delay.Packet != null)
                        {
                            await client.SendAsync(delay.Packet);
                        }
                    }

                    _log.Add($"used {thing.VNum}");
                    ExpectAnswer(AnswerTime);
                    await SettleAsync();
                    continue;
                }

                var drop = _drops.Values.FirstOrDefault(d => wantedDrops.Contains(d.VNum));
                if (drop != null)
                {
                    // The drop stays listed until the server says it is gone.
                    var tries = _pickUpTries[drop.VisualId] = _pickUpTries.GetValueOrDefault(drop.VisualId) + 1;
                    if (tries >= MaxPickUpTries)
                    {
                        _drops.Remove(drop.VisualId);
                    }

                    await WalkNextToAsync(drop.PositionX, drop.PositionY);
                    await client.SendAsync(new GetPacket { PickerType = VisualType.Player, PickerId = client.CharacterId, VisualId = drop.VisualId });
                    await SettleAsync();
                    continue;
                }

                if (await SeeAnswerAsync())
                {
                    continue;
                }

                var open = _portals.Values.Where(p => !p.IsDisabled
                    && p.PortalType is not (PortalType.TsEndClosed or PortalType.Closed or PortalType.ExitClosed)).ToList();
                doors[_room] = open.Select(p => p.PortalId).ToList();
                var door = (Rooms.Count >= exitRefused ? open.FirstOrDefault(p => p.PortalType == PortalType.TsEnd) : null)
                    ?? open.FirstOrDefault(p => p.PortalType != PortalType.TsEnd && !taken.Contains((_room, p.PortalId)))
                    ?? Backtrack(open, edges, taken, doors);
                if (door == null)
                {

                    // A monster that walked off while being hit is worth another try once nothing else is left.
                    _retried.UnionWith(_unreachable);
                    _unreachable.Clear();
                    idle++;
                    // A room left by the wrong door, or one whose way on opened after it was left, is only found
                    // again by going back through the doors already taken, as a player would.
                    if (idle % RetraceAfter == 0 && retraced < 3 && taken.Count > 0)
                    {
                        retraced++;
                        taken.Clear();
                        _log.Add("going through every door again");
                        continue;
                    }

                    // An objective met while waiting, such as a talk a room clock brings, lets the exit through.
                    exitRefused = 0;
                    _log.Add("waiting");
                    // A player watching the room's red clock moves on when it runs out, not at their next look.
                    if (_redClockEnds is { } ends && ends - _elapsed < IdlePause)
                    {
                        // From what was last read, so a stop that came in since is not missed.
                        var ticking = _read;
                        if (ends + PastTheRedClock > _elapsed)
                        {
                            await AdvanceAsync("waiting", ends + PastTheRedClock - _elapsed);
                        }

                        // The world runs out the clock on its own time, not in answer to a packet, and time moved on
                        // before it has would come off the run's own clock.
                        var looked = Stopwatch.StartNew();
                        while (looked.Elapsed < RedClockStopWait
                            && !client.Since<EventPacket>(ticking).Any(e => e.Type == EventPacketType.RedTimer && e.State == EventTimerState.Stopped))
                        {
                            await Task.Delay(50);
                        }
                    }
                    else
                    {
                        await AdvanceAsync("waiting", IdlePause);
                    }

                    await SettleAsync();
                    continue;
                }

                var from = _room;
                taken.Add((from, door.PortalId));
                _log.Add($"door {door.PortalId} from {from}");
                if (_position == (door.SourceX, door.SourceY))
                {
                    await WalkToAsync((short)(door.SourceX + (door.SourceX > 1 ? -1 : 1)), door.SourceY);
                }

                await WalkToAsync(door.SourceX, door.SourceY);
                await WaitOutAsync("doors", _lastDoor, PortalPause);
                _lastDoor = _elapsed;
                var asked = client.Mark();
                going = (from, door.PortalId);
                await client.SendAsync(new PreqPacket());
                // A room is only known once its marker, sent after its doors, has come.
                var waited = Stopwatch.StartNew();
                while (waited.Elapsed < TimeSpan.FromSeconds(3) && !client.Since(asked)
                    .SkipWhile(p => p is not AtPacket at || at.CharacterId != client.CharacterId)
                    .Any(p => raid || p is RsfpPacket) && !client.Since(asked).Any(p => p is DlgiPacket or ScorePacket or ScoreFailedPacket))
                {
                    await Task.Delay(100);
                }

                await SettleAsync();
                if (_room != from)
                {
                    idle = 0;
                }
                else if (door.PortalType == PortalType.TsEnd && _end == null
                    && client.Since<MsgiPacket>(asked).Any(m => m.Message == Game18NConstString.HaveIncompleteMission))
                {
                    exitRefused = Rooms.Count + 1;
                    _log.Add("the exit refused");
                }
                else if (!client.Since<DlgiPacket>(asked).Any())
                {
                    taken.Remove((from, door.PortalId));
                    idle++;
                    _log.Add($"door {door.PortalId} at {door.SourceX},{door.SourceY} did not open");
                }
            }

            return _end;
        }

        private bool IsBoss(InPacket monster) => monster.VNum == boss?.ToString();

        private int Distance(short x, short y) => Math.Max(Math.Abs(x - _position.X), Math.Abs(y - _position.Y));

        // What the server answers to a packet is sent while it handles it, so once it has handled
        // everything sent so far, the answers are in.
        private async Task SettleAsync()
        {
            await client.HandledAsync();
            Read();
        }

        private Task WalkNextToAsync(short x, short y) =>
            Distance(x, y) <= 1 ? Task.CompletedTask : WalkToAsync((short)(x + Math.Sign(_position.X - x)), (short)(y + Math.Sign(_position.Y - y)));

        // A step the server refuses, such as one sent while the map change is still being applied, is answered
        // with a tp to where the character really stands, so the walk starts again from there.
        private async Task WalkToAsync(short x, short y)
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                Read();
                var walking = client.Mark();
                while (_position != (x, y))
                {
                    _position = ((short)(_position.X + Math.Clamp(x - _position.X, -Stride, Stride)),
                        (short)(_position.Y + Math.Clamp(y - _position.Y, -Stride, Stride)));
                    await AdvanceAsync("walking", StrideTime);
                    await client.WalkAsync(_position.X, _position.Y);
                    // The next advance has to come after this step is handled, or the server sees two
                    // strides in the time of one.
                    await client.HandledAsync();
                }

                await SettleAsync();
                if (client.Since<TpPacket>(walking).LastOrDefault(IsMine) is not { } refused)
                {
                    return;
                }

                _position = (refused.X, refused.Y);
                _log.Add($"step refused at {refused.X},{refused.Y}");
            }
        }

        private bool IsMine(TpPacket tp) => tp.VisualType == VisualType.Player && tp.VisualId == client.CharacterId;

        private void Read()
        {
            var received = client.Received;
            for (; _read < received.Count; _read++)
            {
                switch (received[_read])
                {
                    case AtPacket at when at.CharacterId == client.CharacterId:
                        _log.Add($"entered map {at.MapId} at {at.PositionX},{at.PositionY}");
                        _map = at.MapId;
                        _position = (at.PositionX, at.PositionY);
                        if (raid)
                        {
                            _room = (at.MapId, 0);
                        }

                        _redClockEnds = null;
                        _monsters.Clear();
                        _unreachable.Clear();
                        _retried.Clear();
                        _objects.Clear();
                        _drops.Clear();
                        _portals.Clear();
                        break;
                    case RsfpPacket room when !raid:
                        _log.Add($"room {room.MapX},{room.MapY}");
                        _room = (room.MapX, room.MapY);
                        break;
                    case TpPacket tp when IsMine(tp):
                        _position = (tp.X, tp.Y);
                        break;
                    case InPacket seen when seen.VisualType == VisualType.Monster:
                        _monsters[seen.VisualId] = seen;
                        _bossSeen ??= IsBoss(seen) ? _elapsed : null;
                        break;
                    case InPacket seen when seen.VisualType == VisualType.Object:
                        _objects[seen.VisualId] = seen;
                        break;
                    case MovePacket moved when moved.VisualType == VisualType.Monster && _monsters.TryGetValue(moved.VisualEntityId, out var walker):
                        walker.PositionX = moved.MapX;
                        walker.PositionY = moved.MapY;
                        break;
                    case TpPacket tp when tp.VisualType == VisualType.Monster && _monsters.TryGetValue(tp.VisualId, out var jumper):
                        jumper.PositionX = tp.X;
                        jumper.PositionY = tp.Y;
                        _unreachable.Remove(tp.VisualId);
                        break;
                    case OutPacket gone when gone.VisualType == VisualType.Monster:
                        _monsters.Remove(gone.VisualId);
                        break;
                    case OutPacket gone when gone.VisualType == VisualType.Object:
                        _objects.Remove(gone.VisualId);
                        _drops.Remove(gone.VisualId);
                        break;
                    case DiePacket died when died.TargetVisualType == VisualType.Monster:
                        _monsters.Remove(died.TargetId);
                        break;
                    case SuPacket hit when hit.TargetVisualType == VisualType.Monster && !hit.TargetIsAlive:
                        _monsters.Remove(hit.TargetId);
                        break;
                    // Logged when it moves by more than a second, so a run out of time shows where its time went.
                    case EventPacket { Type: EventPacketType.TSTimer, State: EventTimerState.Running, Parameter: { } left }:
                        var ends = _elapsed + TimeSpan.FromMilliseconds(left * 100);
                        if (_runClockEnds is not { } known || (ends - known).Duration() > TimeSpan.FromSeconds(1))
                        {
                            _log.Add($"run clock {left / 10}s");
                        }

                        _runClockEnds = ends;
                        break;
                    case EventPacket { Type: EventPacketType.RedTimer } red:
                        _redClockEnds = red.State != EventTimerState.Stopped && red.Parameter is { } deciseconds
                            ? _elapsed + TimeSpan.FromMilliseconds(deciseconds * 100)
                            : null;
                        break;
                    case DropPacket drop:
                        _drops[drop.VisualId] = drop;
                        break;
                    case GpPacket portal:
                        _log.Add($"portal {portal.PortalId} {portal.PortalType}{(portal.IsDisabled ? " shut" : "")}");
                        _portals[portal.PortalId] = portal;
                        break;
                    case NpcReqPacket talk:
                        _talks.Add(talk.TargetId);
                        break;
                    case DlgiPacket question:
                        _questions.Add(question);
                        break;
                    case ScorePacket or ScoreFailedPacket:
                    case RaidbfPacket { Type: RaidBannerType.BossDefeated }:
                        _end ??= received[_read];
                        break;
                }
            }
        }

        private GpPacket? Backtrack(List<GpPacket> open, Dictionary<((long, long), int), (long, long)> edges,
            HashSet<((long, long), int)> taken, Dictionary<(long, long), List<int>> doors)
        {
            var first = new Dictionary<(long, long), int> { [_room] = -1 };
            var queue = new Queue<(long, long)>();
            queue.Enqueue(_room);
            while (queue.Count > 0)
            {
                var room = queue.Dequeue();
                if (room != _room && doors.TryGetValue(room, out var exits) && exits.Any(p => !taken.Contains((room, p))))
                {
                    return open.FirstOrDefault(p => p.PortalId == first[room]);
                }

                foreach (var edge in edges.Where(e => e.Key.Item1 == room && !first.ContainsKey(e.Value)))
                {
                    if (room == _room && open.All(p => p.PortalId != edge.Key.Item2))
                    {
                        continue;
                    }

                    first[edge.Value] = room == _room ? edge.Key.Item2 : first[room];
                    queue.Enqueue(edge.Value);
                }
            }

            return null;
        }

        private static IEnumerable<string> Collapse(List<string> log)
        {
            for (var i = 0; i < log.Count;)
            {
                var same = 1;
                while (i + same < log.Count && log[i + same] == log[i])
                {
                    same++;
                }

                yield return same > 1 ? $"{log[i]} x{same}" : log[i];
                i += same;
            }
        }

        public string Describe() =>
            $"room {_room} on map {_map} at {_position}, {Rooms.Count} rooms, {Kills} kills; monsters "
            + string.Join(",", _monsters.Values.Select(m => $"{m.VNum}@{m.PositionX},{m.PositionY}")) + "; doors "
            + string.Join(",", _portals.Values.Select(p => $"{p.PortalId}@{p.SourceX},{p.SourceY}:{p.PortalType}{(p.IsDisabled ? " shut" : "")}"))
            + "; objects " + string.Join(",", _objects.Values.Select(o => $"{o.VNum}@{o.PositionX},{o.PositionY}"))
            + "; " + string.Join(" | ", Collapse(_log).TakeLast(40))
            + "; time " + string.Join(", ", _spent.Select(t => $"{t.Key} {t.Value.TotalSeconds}s"));
    }
}
